using System;
using System.Numerics;
using Corruption.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;

namespace Corruption.Windows;

/// The Nameplate page: preview, showing it and the texts.
public sealed partial class MainWindow
{
    private void DrawNameplate(SceneEngine engine)
    {
        var values = engine.OwnPlate;
        Theme.CardBox("preview", () =>
        {
            Theme.MutedText("平时（未兴奋）");
            DrawPlatePreview(PlateComposer.Compose(settings.PlateTemplate, values));
            Theme.MutedText($"动作中或有兴奋度时，每 {settings.PlateCycleSeconds:0.#} 秒与上方文字轮换");
            DrawPlatePreview(PlateComposer.Compose(settings.PlateActTemplate, values));
            Theme.MutedText("刚高潮后，与兴奋度文字轮换");
            DrawPlatePreview(PlateComposer.Compose(settings.PlateClimaxTemplate, values, forceGlow: true));
        }, stripe: Theme.Pink);

        if (!plateRenderer.IsAvailable)
            ImGui.TextColored(Theme.Warning, "名牌叠加层启动失败，无法显示文字。");

        Theme.CardBox("show", () =>
        {
            Theme.Heading(FontAwesomeIcon.Eye, "显示方式");
            var own = settings.PlateShowOwn;
            if (ImGui.Checkbox("我的名牌上方", ref own))
            {
                settings.PlateShowOwn = own;
                settings.Save();
            }
            ImGui.SameLine();
            var partners = settings.PlateShowPartners;
            if (ImGui.Checkbox("其他玩家名牌上方", ref partners))
            {
                settings.PlateShowPartners = partners;
                settings.Save();
            }
            Theme.MutedWrapped("只有你和与你同步的 Corruption 玩家可见，其他人看不到。");

            ImGui.AlignTextToFramePadding();
            Theme.MutedText("称号");
            ImGui.SameLine();
            foreach (var position in new[] { TitlePosition.Above, TitlePosition.Below, TitlePosition.Off })
            {
                if (ImGui.RadioButton(position == TitlePosition.Above ? "文字上方" : position == TitlePosition.Below ? "名字下方" : "关闭",
                        settings.TitlePosition == position))
                {
                    settings.TitlePosition = position;
                    settings.Save();
                }
                ImGui.SameLine();
            }
            ImGui.NewLine();
            Theme.MutedWrapped("称号来自个人资料页的选择，不由阶段决定。即使关闭文字，称号仍可在名字上方显示。");

            var interest = settings.ShowInterestLine;
            if (ImGui.Checkbox("显示身份、角色偏好和状态标签", ref interest))
            {
                settings.ShowInterestLine = interest;
                settings.Save();
            }
            Theme.NewBadge();

            var size = settings.PlateScale;
            ImGui.SetNextItemWidth(180 * Scale);
            if (ImGui.SliderFloat("大小", ref size, 0.5f, 2f, "%.2f"))
            {
                settings.PlateScale = size;
                settings.Save();
            }
            var offset = settings.PlateOffsetY;
            ImGui.SetNextItemWidth(180 * Scale);
            if (ImGui.SliderFloat("高度", ref offset, -40f, 80f, "%.0f"))
            {
                settings.PlateOffsetY = offset;
                settings.Save();
            }
        });

        Theme.CardBox("template", () =>
        {
            Theme.Heading(FontAwesomeIcon.Pen, "文字");
            TextRow("平时", "##steady", settings.PlateTemplate, t => settings.PlateTemplate = t);
            TextRow("兴奋时", "##act", settings.PlateActTemplate, t => settings.PlateActTemplate = t);
            TextRow("高潮时", "##climax", settings.PlateClimaxTemplate, t => settings.PlateClimaxTemplate = t);
            Theme.MutedText("占位符：{tier} 阶段、{level} 等级、{arousal} 兴奋度、{arousalBar} 兴奋条\n{prestige} 星级、{title} 称号、{personality} 性格、{children} 子女数\n{role} 角色偏好、{body} 身份、{tags} 状态标签");

            var unknown = PlateComposer.UnknownTokens(settings.PlateTemplate + settings.PlateActTemplate + settings.PlateClimaxTemplate);
            if (unknown.Count > 0) ImGui.TextColored(Theme.Warning, $"未知占位符：{string.Join(", ", unknown)}");

            var cycle = settings.PlateCycleSeconds;
            ImGui.SetNextItemWidth(180 * Scale);
            if (ImGui.SliderFloat("每条显示秒数", ref cycle, 1f, 15f, "%.0f"))
            {
                settings.PlateCycleSeconds = cycle;
                settings.Save();
            }

            if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Undo, "重置文字"))
            {
                settings.PlateTemplate = PlateComposer.DefaultTemplate;
                settings.PlateActTemplate = PlateComposer.DefaultActTemplate;
                settings.PlateClimaxTemplate = PlateComposer.DefaultClimaxTemplate;
                settings.Save();
            }
            Theme.MutedText("其他玩家也使用这些模板，但填入的是他们自己的数值。");
        });
    }

    private void TextRow(string label, string id, string value, Action<string> set)
    {
        ImGui.AlignTextToFramePadding();
        Theme.MutedText(label);
        ImGui.SameLine(110 * Scale);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        var text = value;
        if (ImGui.InputText(id, ref text, 64))
        {
            set(text);
            settings.Save();
        }
    }

    /// The text roughly as it looks over a character, with its glow, and the title where it's set to go.
    private void DrawPlatePreview(RenderedPlate preview)
    {
        var title = settings.TitlePosition == TitlePosition.Off ? null : preview.Title;
        if (settings.ShowInterestLine && preview.Interest.Length > 0)
            DrawPreviewTitle(new PlateTitle(preview.Interest, PlateComposer.InterestColor));
        if (title is not null && settings.TitlePosition == TitlePosition.Above) DrawPreviewTitle(title);
        DrawPreviewText(preview);
        if (title is not null && settings.TitlePosition == TitlePosition.Below)
        {
            DrawPreviewName();
            DrawPreviewTitle(title);
        }
    }

    private static void DrawPreviewTitle(PlateTitle title)
    {
        ImGui.SetWindowFontScale(1.15f);
        var size = ImGui.CalcTextSize(title.Text);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0, (ImGui.GetContentRegionAvail().X - size.X) / 2f));
        ImGui.TextColored(new Vector4(title.Color, 1f), title.Text);
        ImGui.SetWindowFontScale(1f);
    }

    private static void DrawPreviewName()
    {
        const string name = "你的名字";
        var size = ImGui.CalcTextSize(name);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0, (ImGui.GetContentRegionAvail().X - size.X) / 2f));
        Theme.MutedText(name);
    }

    private static void DrawPreviewText(RenderedPlate preview)
    {
        var text = preview.Text;
        ImGui.SetWindowFontScale(1.35f);
        var size = ImGui.CalcTextSize(text);
        var left = ImGui.GetCursorScreenPos().X + MathF.Max(0, (ImGui.GetContentRegionAvail().X - size.X) / 2f);
        var at = new Vector2(left, ImGui.GetCursorScreenPos().Y);
        var dl = ImGui.GetWindowDrawList();
        if (preview.Glow is { } glow)
        {
            var color = ImGui.GetColorU32(new Vector4(glow, 0.45f));
            var reach = 1.5f * Scale;
            foreach (var (x, y) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, 1), (-1, 1), (1, -1) })
                dl.AddText(at + new Vector2(x, y) * reach, color, text);
        }
        dl.AddText(at, ImGui.GetColorU32(new Vector4(preview.Color, 1f)), text);
        ImGui.Dummy(size);
        ImGui.SetWindowFontScale(1f);
    }
}
