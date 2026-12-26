using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Full-screen list of all achievements (earned ones in gold, locked ones greyed out).
// Created from code by GameUI (pause menu) and MainMenu. Refreshes every time it is opened.
public class AchievementListView : MonoBehaviour
{
    private const float RowHeight = 92f;
    private const float ColumnWidth = 620f;

    private Text header;
    private readonly List<Text> titles = new List<Text>();
    private readonly List<Text> descriptions = new List<Text>();
    private readonly List<Image> markers = new List<Image>();

    public static GameObject Build(Transform parent, UnityAction onBack)
    {
        RectTransform panel = UIFactory.CreateFullScreenRect("AchievementsPanel", parent);
        panel.gameObject.AddComponent<Image>().color = UIFactory.TintColour;

        AchievementListView view = panel.gameObject.AddComponent<AchievementListView>();
        view.BuildContents(panel, onBack);

        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }

    private void BuildContents(RectTransform panel, UnityAction onBack)
    {
        int rows = Mathf.CeilToInt(Achievements.All.Length / 2f);
        float listHeight = rows * RowHeight;

        RectTransform box = UIFactory.CreatePanelBox(panel, new Vector2(ColumnWidth * 2f + 80f, listHeight + 250f), UIFactory.Gold);
        float top = box.sizeDelta.y / 2f;
        Vector2 c = UIFactory.Centre;

        header = UIFactory.MakeText(box, "ACHIEVEMENTS", 56, UIFactory.Gold, TextAnchor.MiddleCenter, c,
            new Vector2(0f, top - 65f), new Vector2(1200f, 80f), FontStyle.Bold);

        float firstRowY = top - 150f;
        for (int i = 0; i < Achievements.All.Length; i++)
        {
            int column = i < rows ? 0 : 1;
            int row = i < rows ? i : i - rows;
            float x = column == 0 ? -ColumnWidth / 2f : ColumnWidth / 2f;
            float y = firstRowY - row * RowHeight;

            RectTransform cell = UIFactory.CreateRect("Achievement", box);
            cell.anchorMin = cell.anchorMax = c;
            cell.anchoredPosition = new Vector2(x, y);
            cell.sizeDelta = new Vector2(ColumnWidth - 30f, RowHeight - 12f);
            cell.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.04f);

            RectTransform marker = UIFactory.CreateRect("Marker", cell);
            marker.anchorMin = new Vector2(0f, 0f);
            marker.anchorMax = new Vector2(0f, 1f);
            marker.pivot = new Vector2(0f, 0.5f);
            marker.sizeDelta = new Vector2(8f, 0f);
            marker.anchoredPosition = Vector2.zero;
            markers.Add(marker.gameObject.AddComponent<Image>());

            titles.Add(UIFactory.MakeText(cell, "", 28, UIFactory.Gold, TextAnchor.MiddleLeft, c,
                new Vector2(10f, 16f), new Vector2(ColumnWidth - 70f, 36f), FontStyle.Bold));
            descriptions.Add(UIFactory.MakeText(cell, "", 20, Color.white, TextAnchor.MiddleLeft, c,
                new Vector2(10f, -18f), new Vector2(ColumnWidth - 70f, 30f), FontStyle.Normal));
        }

        UIFactory.MakeButton(box, "BACK", new Vector2(0f, -top + 65f), UIFactory.Stone, onBack);
    }

    private void OnEnable()
    {
        if (header == null)
            return;

        header.text = $"ACHIEVEMENTS   {Achievements.UnlockedCount} / {Achievements.All.Length}";

        Color lockedText = new Color(1f, 1f, 1f, 0.35f);
        for (int i = 0; i < Achievements.All.Length; i++)
        {
            Achievements.Definition definition = Achievements.All[i];
            bool unlocked = Achievements.IsUnlocked(definition.id);

            titles[i].text = unlocked ? definition.title : definition.title + "   <size=18>(locked)</size>";
            titles[i].color = unlocked ? UIFactory.Gold : lockedText;
            descriptions[i].text = definition.description;
            descriptions[i].color = unlocked ? new Color(1f, 1f, 1f, 0.85f) : lockedText;
            markers[i].color = unlocked ? UIFactory.Ember : new Color(1f, 1f, 1f, 0.12f);
        }
    }
}
