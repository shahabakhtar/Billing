namespace Billing.Application.Exceptions;

public enum LinkProblem
{
    Invalid,
    Expired,
    Used,
    Replaced
}

// A single-use emailed link that can't be used. Returned as 400 with type = Type and key = the problem.
public abstract class LinkException : ApplicationException
{
    protected LinkException(LinkProblem problem, string message) : base(message)
    {
        Problem = problem;
    }

    public LinkProblem Problem { get; }
    public abstract string Type { get; }
}

public class InvitationLinkException(LinkProblem problem) : LinkException(problem, problem switch
{
    LinkProblem.Expired => "This invitation has expired. Ask an admin to send you a new one.",
    LinkProblem.Used => "This invitation was already used. Sign in with your email and password.",
    LinkProblem.Replaced => "A newer invitation was sent to you. Use the link in the latest email.",
    _ => "This invitation link isn't valid. Check that you opened the whole link, or ask an admin to invite you again."
})
{
    public override string Type => "InvitationLink";
}

public class ResetLinkException(LinkProblem problem) : LinkException(problem, problem switch
{
    LinkProblem.Expired => "This reset link has expired. Ask for a new one.",
    LinkProblem.Used => "This reset link was already used. Sign in with your new password, or ask for a new link.",
    LinkProblem.Replaced => "A newer reset link was sent to you. Use the link in the latest email.",
    _ => "This reset link isn't valid. Check that you opened the whole link, or ask for a new one."
})
{
    public override string Type => "ResetLink";
}
