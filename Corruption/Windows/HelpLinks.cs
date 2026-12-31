using Dalamud.Bindings.ImGui;

namespace Corruption.Windows;

internal static class HelpLinks
{
    private const string PopupId = "corruption_help";
    private const string IssuesUrl = "https://github.com/wozaiha/corruption/issues";

    /// Title-bar clicks run outside the window's ID stack, so the click only arms this and Draw opens the popup.
    private static bool openRequested;

    public static void DropRequest() => openRequested = false;
    public static void RequestOpen() => openRequested = true;

    /// Called inside the window's Draw.
    public static void Draw()
    {
        if (openRequested)
        {
            openRequested = false;
            ImGui.OpenPopup(PopupId);
        }

        if (!ImGui.BeginPopup(PopupId))
            return;

        ImGui.TextUnformatted("需要帮助或发现了问题？");
        ImGui.Spacing();

        if (ImGui.Button("开始界面教学"))
        {
            ImGui.CloseCurrentPopup();
            TourService.Current?.Start();
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("逐步介绍主窗口和 HUD，也可输入 /corr tour。");

        if (ImGui.Button("在 GitHub 上反馈"))
            Dalamud.Utility.Util.OpenLink(IssuesUrl);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("github.com/wozaiha/corruption/issues");

        ImGui.EndPopup();
    }
}
