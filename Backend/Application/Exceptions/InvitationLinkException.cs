namespace Billing.Application.Exceptions;

public enum InvitationLinkProblem
{
    Invalid,
    Expired,
    Used,
    Replaced
}

public class InvitationLinkException : ApplicationException
{
    public InvitationLinkException(InvitationLinkProblem problem) : base(MessageFor(problem))
    {
        Problem = problem;
    }

    public InvitationLinkProblem Problem { get; }

    private static string MessageFor(InvitationLinkProblem problem) => problem switch
    {
        InvitationLinkProblem.Expired => "This invitation has expired. Ask an admin to send you a new one.",
        InvitationLinkProblem.Used => "This invitation was already used. Sign in with your email and password.",
        InvitationLinkProblem.Replaced => "A newer invitation was sent to you. Use the link in the latest email.",
        _ => "This invitation link isn't valid. Check that you opened the whole link, or ask an admin to invite you again."
    };
}
