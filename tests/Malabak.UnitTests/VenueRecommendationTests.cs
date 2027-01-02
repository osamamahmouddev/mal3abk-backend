using System.Text;
using FluentAssertions;
using Malabak.Modules.Identity.Application.Common;
using Malabak.Modules.Identity.Application.VenueRecommendations;
using Malabak.Modules.Identity.Domain;
using Malabak.Modules.Identity.Infrastructure;
using Malabak.Modules.Identity.Infrastructure.Services;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Malabak.SharedKernel.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Malabak.UnitTests;

public sealed class VenueRecommendationTests
{
    private static readonly DateTime _now = new(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task CreateAsync_RequiresAtLeastOneLocationMethodAsync()
    {
        await using var db = NewDb();
        var service = CreateService(db, new AuditRecorder());

        var result = await service.CreateAsync(new VenueRecommendationInput("ملعب النخيل", "أحمد", "01012345678", null, " "));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(VenueRecommendationErrors.Invalid);
        (await db.VenueRecommendations.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task CreateAndListAsync_ProtectsContactFieldsAndReturnsLocationForFollowUpAsync()
    {
        await using var db = NewDb();
        var service = CreateService(db, new AuditRecorder());

        var created = await service.CreateAsync(new VenueRecommendationInput(
            "ملعب النخيل", "أحمد", "01012345678", "المعادي، شارع ٩", "https://maps.app.goo.gl/example"));

        created.IsSuccess.Should().BeTrue();
        var stored = await db.VenueRecommendations.SingleAsync();
        Encoding.UTF8.GetString(stored.PhoneEncrypted).Should().NotContain("+201012345678");
        Encoding.UTF8.GetString(stored.OwnerNameEncrypted!).Should().NotContain("أحمد");

        var listed = await service.ListAsync(null, 1, 20);
        listed.Value.TotalCount.Should().Be(1);
        listed.Value.Items.Single().PhoneNumber.Should().Be("+201012345678");
        listed.Value.Items.Single().OwnerName.Should().Be("أحمد");
        listed.Value.Items.Single().LocationDescription.Should().Be("المعادي، شارع ٩");
        listed.Value.Items.Single().LocationUrl.Should().Be("https://maps.app.goo.gl/example");
    }

    [Fact]
    public async Task SetStatusAsync_UpdatesStatusAndAuditsTheChangeAsync()
    {
        await using var db = NewDb();
        var audit = new AuditRecorder();
        var service = CreateService(db, audit);
        var created = await service.CreateAsync(new VenueRecommendationInput("ملعب النخيل", null, "01012345678", "المعادي", null));

        var result = await service.SetStatusAsync(created.Value.Id, VenueRecommendationStatus.Contacted, "تم الاتصال بالملعب", Guid.NewGuid());

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(nameof(VenueRecommendationStatus.Contacted));
        audit.Entries.Should().ContainSingle(entry => entry.Action == "admin.venue_recommendation.status_changed");
    }

    private static VenueRecommendationService CreateService(IdentityDbContext db, IAuditLog audit) =>
        new(db, new PhoneNumberNormalizer(), new TestFieldCipher(), new TestClock(), audit,
            NullLogger<VenueRecommendationService>.Instance);

    private static IdentityDbContext NewDb() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class TestClock : IClock
    {
        public DateTime UtcNow => _now;
        public DateTime CairoNow => TimeZoneInfo.ConvertTimeFromUtc(UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"));
        public DateOnly CairoToday => DateOnly.FromDateTime(CairoNow);
        public TimeZoneInfo CairoTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
    }

    private sealed class TestFieldCipher : IFieldCipher
    {
        public ValueTask<byte[]> EncryptAsync(string plaintext, FieldEncryptionContext context, CancellationToken cancellationToken = default)
        {
            var bytes = Encoding.UTF8.GetBytes($"{context.RowId:D}:{context.Table}:{context.Column}:{plaintext}");
            for (var index = 0; index < bytes.Length; index++) bytes[index] ^= 0x5A;
            return ValueTask.FromResult(bytes);
        }

        public ValueTask<string> DecryptAsync(byte[] ciphertext, FieldEncryptionContext context, CancellationToken cancellationToken = default)
        {
            var bytes = ciphertext.ToArray();
            for (var index = 0; index < bytes.Length; index++) bytes[index] ^= 0x5A;
            var value = Encoding.UTF8.GetString(bytes);
            var prefix = $"{context.RowId:D}:{context.Table}:{context.Column}:";
            if (!value.StartsWith(prefix, StringComparison.Ordinal)) throw new InvalidOperationException("Invalid test ciphertext.");
            return ValueTask.FromResult(value[prefix.Length..]);
        }

        public ValueTask<bool> NeedsReEncryptionAsync(byte[] ciphertext, CancellationToken cancellationToken = default) => ValueTask.FromResult(false);
    }

    private sealed class AuditRecorder : IAuditLog
    {
        public List<AuditEntry> Entries { get; } = [];

        public Task RecordAsync(AuditEntry entry, CancellationToken cancellationToken = default)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }
}
