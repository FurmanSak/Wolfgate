namespace Content.Server._WG.NpcCrew;

/// <summary>
/// Marks a body a player has been in. It stays after they disconnect or ghost, so the crew monitor keeps listing SSD
/// and dead players while leaving out NPCs no one has played (#626).
/// </summary>
[RegisterComponent]
public sealed partial class WGPlayerBodyComponent : Component;
