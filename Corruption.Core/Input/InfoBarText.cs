namespace Corruption.Core;

/// The server info bar's text. The bar is often in screenshots and streams, so it never names a partner or an animation.
public static class InfoBarText
{
    public static string Of(double arousal, SceneState state) => state switch
    {
        SceneState.Earning => $"♥ {Math.Floor(arousal):0} 收益中",
        SceneState.Waiting => $"♥ {Math.Floor(arousal):0} 等待中",
        SceneState.Paused => $"♥ {Math.Floor(arousal):0} 已暂停",
        _ => $"♥ {Math.Floor(arousal):0}",
    };
}
