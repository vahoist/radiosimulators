namespace RadioSimulator.Ui.Layout;

/// <summary>What update.js of the web app knows about offline use.</summary>
/// <param name="Offline">"preparing", "ready", "failed", "insecure" or "unsupported".</param>
/// <param name="CanInstall">True when the browser lets the app show its own install button.</param>
/// <param name="Installed">True when the app runs in its own window.</param>
public sealed record OfflineState(string Offline, bool CanInstall, bool Installed);
