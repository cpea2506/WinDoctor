namespace WinDoctor.Core.Models;

/// <summary>
/// How a message should look to the user. The UI maps it to an InfoBar severity, so view models stay free of UI types.
/// </summary>
public enum NoticeLevel
{
    /// <summary>
    /// A neutral message.
    /// </summary>
    Info,

    /// <summary>
    /// Something worked.
    /// </summary>
    Success,

    /// <summary>
    /// Something needs attention.
    /// </summary>
    Warning,

    /// <summary>
    /// Something failed.
    /// </summary>
    Error,
}
