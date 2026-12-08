namespace WinDoctor.Core.Models;

/// <summary>
/// How a message should look to the user. The UI maps it to an InfoBar severity, so view models stay free of UI types.
/// </summary>
public enum NoticeLevel { Info, Success, Warning, Error }
