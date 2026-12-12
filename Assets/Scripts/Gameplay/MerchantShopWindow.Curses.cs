using System.Collections.Generic;
using UnityEngine;

namespace TCT.Gameplay
{
    internal sealed partial class MerchantShopWindow
    {
        private const float CurseNodeSize = 53f;
        private const float CurseNodeLabelHeight = 32f;


        private readonly ExpeditionMenu menu;
        private readonly List<DemonDefinition> acquiredCurses = new();
        private Vector2 curseScroll;
        private DemonDefinition activeCurse;
        private DemonDefinition.Upgrade activeNode;

        internal bool BackFromCurseTree()
        {
            bool wasOpen = activeCurse;
            activeCurse = null;
            activeNode = null;
            menu.CurseEffects.ResetHover();
            return wasOpen;
        }

        private void DrawCurses(DemoExpedition expedition)
        {
            menu.CollectAcquiredCurses(acquiredCurses);
            if (activeCurse)
            {
                if (acquiredCurses.Contains(activeCurse))
                {
                    DrawCurseTree(expedition, activeCurse);
                    return;
                }
                BackFromCurseTree();
            }

            Label(new Rect(401, 101, 650, 41), "Проклятия", 33, Ink, look.serifBold);
            var field = new Rect(400, 150, 665, 400);
            DrawCurseFrame(field, 0.7f);
            if (acquiredCurses.Count == 0)
            {
                DrawSeal(new Rect(682, 236, 100, 100), menu.CurseSigil, 0.26f);
                Label(new Rect(416, 349, 633, 38), expedition.CurseText("empty"), 23, Ink, look.serifBold,
                    TextAnchor.MiddleCenter);
                Label(new Rect(424, 389, 617, 48), expedition.CurseText("hint"), 17, Faded, look.serifItalic,
                    TextAnchor.UpperCenter, true);
                return;
            }

            var view = new Rect(414, 164, 635, 371);
            const int columns = 3;
            const float strideX = 206, strideY = 194;
            int rows = (acquiredCurses.Count + columns - 1) / columns;
            var content = new Rect(0, 0, columns * strideX - 8, rows * strideY - 12);
            curseScroll = GUI.BeginScrollView(view, curseScroll, content, GUIStyle.none, GUI.skin.verticalScrollbar);
            try
            {
                for (int i = 0; i < acquiredCurses.Count; i++)
                {
                    var curse = acquiredCurses[i];
                    var card = new Rect(3 + i % columns * strideX, 2 + i / columns * strideY, 190, 174);
                    bool hovered = card.Contains(Event.current.mousePosition);
                    DrawCurseFrame(card, hovered ? 1f : 0.85f);
                    DrawSeal(new Rect(card.center.x - 42, card.y + 13, 84, 84), curse.portrait, 0.9f);
                    string name = CurseName(expedition, curse);
                    int dash = name.IndexOf(" — ", System.StringComparison.Ordinal);
                    var title = new Rect(card.x + 10, card.y + 101, card.width - 20, 64);
                    if (dash >= 0)
                    {
                        Label(new Rect(title.x, title.y, title.width, 22), name.Substring(0, dash), 15,
                            Faded, look.serif, TextAnchor.MiddleCenter);
                        title.yMin += 22;
                        name = name.Substring(dash + 3);
                    }
                    Label(title, name, 23, Ink, look.serifBold, TextAnchor.MiddleCenter, true);
                    if (GUI.Button(card, GUIContent.none, GUIStyle.none))
                    {
                        activeCurse = curse;
                        activeNode = null;
                    }
                }
            }
            finally
            {
                GUI.EndScrollView();
            }
        }

        private void DrawCurseTree(DemoExpedition expedition, DemonDefinition curse)
        {
            if (InkButton(new Rect(400, 104, 126, 35), expedition.CurseText("back"), true))
            {
                BackFromCurseTree();
                return;
            }

            Label(new Rect(538, 100, 527, 42), CurseName(expedition, curse), 25, Ink, look.serifBold,
                TextAnchor.MiddleLeft, true);

            var field = new Rect(400, 151, 413, 399);
            var details = new Rect(826, 151, 239, 399);
            DrawCurseFrame(field, 0.7f);
            DrawCurseFrame(details, 0.8f);
            Label(new Rect(field.x + 15, field.y + 7, field.width - 30, 31), expedition.CurseText("tree"), 21,
                Ink, look.serifBold);
            CurseStroke(new Vector2(field.x + 14, field.y + 42), new Vector2(field.xMax - 14, field.y + 42), 4, 0.7f);

            foreach (var node in curse.upgrades)
            {
                if (node == null || curse.FindUpgrade(node.id) != node) continue;
                foreach (string prerequisite in node.prerequisites)
                {
                    var parent = curse.FindUpgrade(prerequisite);
                    if (parent == null || parent == node) continue;
                    DrawCurseLink(field, parent, node, expedition.Demons.IsUnlocked(curse, parent.id));
                }
            }

            bool hasNodes = false;
            foreach (var node in curse.upgrades)
            {
                if (node == null || curse.FindUpgrade(node.id) != node) continue;
                hasNodes = true;
                DrawCurseNode(expedition, curse, node, NodeCenter(field, node));
            }

            if (!hasNodes)
                Label(field, "У этого проклятия пока нет улучшений", 17, Faded, look.serifItalic, TextAnchor.MiddleCenter);
            DrawCurseDetails(expedition, curse, details, hasNodes);
        }

        private static Vector2 NodeCenter(Rect field, DemonDefinition.Upgrade node) => new(
            Mathf.Lerp(field.xMin + 68, field.xMax - 68, node.position.x),
            Mathf.Lerp(field.yMin + 79, field.yMax - 72, node.position.y));

        private void DrawCurseLink(Rect field, DemonDefinition.Upgrade parent, DemonDefinition.Upgrade node, bool unlocked)
        {
            Vector2 start = NodeCenter(field, parent);
            Vector2 end = NodeCenter(field, node);
            Vector2 delta = end - start;
            if (delta.sqrMagnitude < 1f) return;
            float opacity = unlocked ? 0.93f : 0.46f;
            if (Mathf.Abs(delta.x) > CurseNodeSize)
            {
                // Side attachments keep the diagonals clear of the captions below the seals.
                var inset = new Vector2(Mathf.Sign(delta.x) * (CurseNodeSize / 2f - 1f), 0);
                var rise = Vector2.up * (CurseNodeSize * 0.24f);
                CurseStroke(start + inset - rise, end - inset - rise, 7, opacity);
                return;
            }

            Vector2 direction = delta.normalized;
            float edge = (CurseNodeSize / 2f - 1f) / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            // Leave room for the caption that lies between vertically linked nodes.
            float caption = Mathf.Abs(delta.x) < 1f ? CurseNodeLabelHeight : 0f;
            if (delta.magnitude <= edge * 2f + caption) return;
            if (direction.y > 0) start += direction * caption;
            else end -= direction * caption;
            CurseStroke(start + direction * edge, end - direction * edge, 7, opacity);
        }

        private void DrawCurseNode(DemoExpedition expedition, DemonDefinition curse, DemonDefinition.Upgrade node,
            Vector2 center)
        {
            const float half = CurseNodeSize / 2f;
            var nodeRect = new Rect(center.x - half, center.y - half, CurseNodeSize, CurseNodeSize);
            var caption = new Rect(center.x - 65, nodeRect.yMax + 2, 130, CurseNodeLabelHeight - 2);
            var target = new Rect(nodeRect.x, nodeRect.y, nodeRect.width, nodeRect.height + CurseNodeLabelHeight);
            bool selected = node == activeNode;
            bool unlocked = expedition.Demons.IsUnlocked(curse, node.id);
            bool ready = expedition.Demons.MeetsPrerequisites(curse, node);
            float strength = selected || unlocked ? 1f : ready ? 0.69f : 0.36f;
            if (selected)
                Tex(nodeRect, Texture2D.whiteTexture, new Color(Ink.r, Ink.g, Ink.b, 0.13f), ScaleMode.StretchToFill);
            DrawCurseFrame(nodeRect, strength);
            menu.CurseEffects.DrawHover(node, new Rect(center.x - 45, center.y - 45, 90, 90), target);
            if (unlocked && curse == expedition.UnlockedBelfryCurse) CurseMenuEffects.DrawUnlockedOutline(nodeRect);
            DrawSeal(new Rect(nodeRect.x + 5, nodeRect.y + 5, nodeRect.width - 10, nodeRect.height - 10),
                node.icon ? node.icon : curse.portrait, strength);
            Label(caption, NodeName(expedition, curse, node), 14, ready || unlocked ? Ink : Faded,
                selected || unlocked ? look.serifBold : look.serif, TextAnchor.UpperCenter, true);
            if (GUI.Button(target, GUIContent.none, GUIStyle.none)) activeNode = node;
        }

        private void DrawCurseDetails(DemoExpedition expedition, DemonDefinition curse, Rect panel, bool hasNodes)
        {
            float left = panel.x + 15, width = panel.width - 30;
            var node = activeNode;
            if (node == null)
            {
                DrawSeal(new Rect(panel.center.x - 50, panel.y + 27, 100, 100), curse.portrait, 0.90f);
                Label(new Rect(left, panel.y + 151, width, 161),
                    curse == expedition.UnlockedBelfryCurse ? expedition.CurseText("desc") : curse.description,
                    16, Ink, look.serif, TextAnchor.UpperLeft, true);
                if (hasNodes)
                    Label(new Rect(left, panel.yMax - 71, width, 58), expedition.CurseText("select"), 16,
                        Faded, look.serifItalic, TextAnchor.MiddleCenter, true);
                return;
            }

            DrawSeal(new Rect(panel.center.x - 37, panel.y + 18, 74, 74), node.icon ? node.icon : curse.portrait, 0.9f);
            Label(new Rect(left, panel.y + 101, width, 56), NodeName(expedition, curse, node), 23,
                Ink, look.serifBold, TextAnchor.MiddleLeft, true);
            Label(new Rect(left, panel.y + 161, width, 124),
                curse == expedition.UnlockedBelfryCurse ? expedition.CurseText(node.id + ".desc") : node.description,
                17, Ink, look.serif, TextAnchor.UpperLeft, true);

            bool unlocked = expedition.Demons.IsUnlocked(curse, node.id);
            bool ready = expedition.Demons.MeetsPrerequisites(curse, node);
            bool affordable = expedition.CanAfford(node.cost);
            string cost = expedition.CurseText("free");
            if (node.cost.amount != 0)
            {
                if (node.cost.amount > 0 && node.cost.resource)
                {
                    string resource = curse == expedition.UnlockedBelfryCurse
                        ? expedition.CurseText("blood") : node.cost.resource.displayName;
                    string amount = expedition.Total(node.cost.resource).ToString("N0", Ru);
                    cost = $"{resource}  {amount} / {node.cost.amount.ToString("N0", Ru)}";
                }
                else cost = "Стоимость не задана";
            }
            Label(new Rect(left, panel.yMax - 98, width, 32), cost, 16, Faded, look.serif,
                TextAnchor.MiddleCenter);
            string action = unlocked ? "owned" : !ready ? "need" : !affordable ? "poor" : "buy";
            if (InkButton(new Rect(left, panel.yMax - 59, width, 45), expedition.CurseText(action),
                    !unlocked && ready && affordable))
                expedition.Demons.TryUnlock(expedition, curse, node);
        }

        private static string CurseName(DemoExpedition expedition, DemonDefinition curse) =>
            (curse == expedition.UnlockedBelfryCurse ? expedition.CurseText("name") : curse.displayName) ?? "";

        private static string NodeName(DemoExpedition expedition, DemonDefinition curse, DemonDefinition.Upgrade node) =>
            curse == expedition.UnlockedBelfryCurse ? expedition.CurseText(node.id + ".name") : node.displayName;

        private void DrawSeal(Rect rect, Texture2D texture, float opacity) =>
            Tex(rect, texture ? texture : menu.CurseSigil, new Color(Ink.r, Ink.g, Ink.b, opacity), ScaleMode.ScaleToFit);

        private void DrawCurseFrame(Rect rect, float opacity)
        {
            if (!look.card || Event.current.type != EventType.Repaint) return;

            // Keep the brush edges thin when the shop's row texture frames a tall panel.
            const float edgeSlice = 0.14f;
            float edgeHeight = Mathf.Min(rect.height * edgeSlice, 12f);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, previous.a * opacity);
            GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y, rect.width, edgeHeight),
                look.card, new Rect(0, 1f - edgeSlice, 1, edgeSlice));
            GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y + edgeHeight, rect.width, rect.height - 2f * edgeHeight),
                look.card, new Rect(0, edgeSlice, 1, 1f - 2f * edgeSlice));
            GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.yMax - edgeHeight, rect.width, edgeHeight),
                look.card, new Rect(0, 0, 1, edgeSlice));
            GUI.color = previous;
        }

        private void CurseStroke(Vector2 start, Vector2 end, float thickness, float opacity)
        {
            if (Event.current.type != EventType.Repaint) return;
            var delta = end - start;
            Matrix4x4 previous = GUI.matrix;
            var rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            GUI.matrix = previous * Matrix4x4.TRS(start, rotation, Vector3.one);
            Tex(new Rect(0, -thickness / 2f, delta.magnitude, thickness),
                look.underline, new Color(Ink.r, Ink.g, Ink.b, opacity), ScaleMode.StretchToFill);
            GUI.matrix = previous;
        }
    }
}
