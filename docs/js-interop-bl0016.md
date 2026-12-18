# Fixing BL0016 (unguarded JS interop calls)

BL0016 is a .NET 11 Blazor analyzer warning:

```
warning BL0016: JS interop call 'InvokeVoidAsync' is not guarded with a try/catch block.
```

A JS interop call made after the Blazor Server circuit, Blazor Hybrid web view, or
(Photino) window is gone throws `JSDisconnectedException`. Unguarded, that exception
tears down the component (or surfaces as an unhandled error during shutdown).

Upstream ships no code fix in most project types, so Styly can apply the fix as a
formatting pass.

## Enabling it

In `.styly.toml`:

```toml
[format.jsInterop]
guardUnguardedCalls = true
```

Or for a single file:

```bash
styly format-file path/to/TagSelector.razor.cs --guard-js-interop
```

The option is off by default: wrapping a call changes runtime behaviour, so Styly only
does it when asked.

## What it generates

```csharp
try
{
    await JS.InvokeVoidAsync("x");
}
catch (JSDisconnectedException)
{
}
```

Only `JSDisconnectedException` is caught - the circuit/web view is already gone, so
there is nothing left to update. Real JavaScript errors (`JSException`) and other
failures still propagate. (The upstream code fix catches and swallows all
`Exception`s, which would hide those bugs.) When the file has no
`using Microsoft.JSInterop;`, the catch type is emitted fully qualified so the
generated code always compiles.

## Scope and limitations

Deliberately conservative, matching Styly's other rewriters:

- Only **standalone expression statements** are wrapped, i.e. calls whose result is
  already discarded (`await JS.InvokeVoidAsync(...);`, `_ = await JS.InvokeAsync<T>(...);`).
  Calls whose result is used - assignments, `return`, arguments, conditions - are left
  alone, because swallowing a disconnect there would require inventing a fallback value.
  Guard those by hand (or restructure them into a helper).
- Calls already inside a `try` block **with a catch clause** (in the same lambda/local
  function) are never wrapped again. A `try/finally` without `catch` does not count.
- Detection mirrors the analyzer when the types resolve: methods on types implementing
  `IJSRuntime`, `IJSInProcessRuntime`, `IJSObjectReference`, or
  `IJSInProcessObjectReference`, including the `*Extensions` helper classes. Styly's
  workspace has no Blazor reference, so unresolved calls fall back to a syntactic
  heuristic: `InvokeVoidAsync` by name (that name only exists on the JS interop APIs),
  and `InvokeAsync` only when the receiver looks like a JS runtime (`JS`, `jsRuntime`, ...),
  so `ComponentBase.InvokeAsync` is not mistaken for interop.
- Applies to `.cs` / `.razor.cs` code-behind files. `@code` blocks inside `.razor`
  markup are not plain C# documents and are not processed.
- Do not enable this in reusable wrapper/service code that deliberately lets
  `JSDisconnectedException` propagate to its caller - there, suppress BL0016 with a
  justification instead of wrapping.
