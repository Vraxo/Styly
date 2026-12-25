namespace Styly.Diagnostics;

public sealed record DiagnosticAdvice(string Id, string Guidance, bool OfferSdkFix, bool OfferNativeFix = false)
{
    public bool OfferAutomaticFix => OfferSdkFix || OfferNativeFix;
}
