using Malabak.SharedKernel;

namespace Malabak.Modules.Community.Application;

public static class ChatLinkPolicy
{
    public static Error? Validate(bool isGlobalRoom, bool isVerifiedMember, string normalizedBody)
    {
        if (!ChatLinkDetector.ContainsLink(normalizedBody))
        {
            return null;
        }

        if (!isGlobalRoom)
        {
            return ChatErrors.MessageRejected;
        }

        return isVerifiedMember ? null : ChatErrors.LinksRequireVerifiedMember;
    }
}
