namespace Styly.JsInterop;

/// <summary>
/// Options for fixing BL0016 ("JS interop call is not guarded with a try/catch block").
/// </summary>
public class JsInteropOptions
{
    /// <summary>
    /// Wrap unguarded JS interop calls in a
    /// <c>try { ... } catch (JSDisconnectedException) { }</c> block.
    /// Opt-in, because wrapping changes runtime behaviour: only standalone
    /// expression statements are wrapped (see <c>JsInteropGuardRewriter</c>).
    /// </summary>
    public bool GuardUnguardedCalls { get; set; }
}
