namespace ApexPost.Admin.Security;

/// <summary>
/// The panel's content security policy (SF-21). The panel serves everything it needs itself: its scripts, styles,
/// images and fonts come from its own origin, and an interactive page talks to its own origin only, over the circuit's
/// WebSocket. Nothing inline runs, nothing may frame a page, and a form may post only to the panel.
/// </summary>
public static class AdminContentSecurityPolicy
{
    public const string Value =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; "
        + "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
}
