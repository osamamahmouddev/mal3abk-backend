namespace Malabak.SharedKernel.Contracts;

public enum TransactionalMessageChannel
{
    WhatsApp = 1
}

/// <summary>Cost-controlled transactional messaging. Implementations must not log message bodies.</summary>
public interface ITransactionalMessageSender
{
    Task<bool> SendAsync(string toE164, string body, string template, TransactionalMessageChannel channel,
        CancellationToken cancellationToken = default);
}
