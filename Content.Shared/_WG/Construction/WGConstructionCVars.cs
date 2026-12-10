using Robust.Shared.Configuration;

namespace Content.Shared._WG.Construction;

/// <summary>Settings for flatpacks.</summary>
[CVarDefs]
public sealed class WGConstructionCVars
{
    /// <summary>Share of its machine's estimated price a flatpack sells for (#416). Zero keeps the flatpack's own price.</summary>
    public static readonly CVarDef<float> FlatpackResaleShare =
        CVarDef.Create("wg.flatpack.resale_share", 0.8f, CVar.SERVERONLY);
}
