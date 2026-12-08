using Malabak.SharedKernel.Contracts;

namespace Malabak.Modules.Identity.Infrastructure.Services;

public sealed class CodeFiyeTransactionalMessageSender : ITransactionalMessageSender
{
    private readonly CodeFiyeClient _client;

    public CodeFiyeTransactionalMessageSender(CodeFiyeClient client) => _client = client;

    public Task<bool> SendAsync(string toE164, string body, string template, TransactionalMessageChannel channel,
        CancellationToken cancellationToken = default) =>
        _client.SendMessageAsync(toE164, body, template, cancellationToken);
}

public sealed class MetaWhatsAppTransactionalMessageSender : ITransactionalMessageSender
{
    private readonly MetaWhatsAppClient _client;

    public MetaWhatsAppTransactionalMessageSender(MetaWhatsAppClient client) => _client = client;

    public Task<bool> SendAsync(string toE164, string body, string template, TransactionalMessageChannel channel,
        CancellationToken cancellationToken = default) =>
        _client.SendMessageAsync(toE164, body, template, cancellationToken);
}
