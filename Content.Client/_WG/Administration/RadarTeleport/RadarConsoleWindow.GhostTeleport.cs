using Content.Client._WG.Administration.RadarTeleport;

namespace Content.Client.Shuttles.UI;

public sealed partial class RadarConsoleWindow
{
    /// <summary>A ghost's click on the plain mass scanner teleports it there (#1518).</summary>
    private void WgAttachGhostTeleport()
    {
        var teleport = IoCManager.Resolve<IEntityManager>().System<RadarTeleportSystem>();
        RadarScreen.OnRadarClick += coords => teleport.RequestGhostTeleport(coords);
    }
}
