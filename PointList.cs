using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The native UnitItem reads a live Unit on every refresh. Point rows share
// its layout container, but never participate in that component's lifecycle.
internal sealed class PointList
{
    sealed class Row
    {
        public GameObject Root;
        public TextMeshProUGUI Name, Range;
        public int Id;
    }

    readonly List<Row> rows = new List<Row>();
    readonly System.Action<int> deselect;
    readonly System.Action<string> log;
    TargetListSelector selector;
    Transform container;
    RectTransform template;
    TextMeshProUGUI nameStyle, rangeStyle;
    float refresh;
    int revision = -1;

    public PointList(System.Action<int> deselect, System.Action<string> log)
    {
        this.deselect = deselect;
        this.log = log;
    }

    public void Clear()
    {
        foreach (var row in rows)
            if (row.Root)
            {
                row.Root.SetActive(false);
                Object.Destroy(row.Root);
            }
        rows.Clear();
        selector = null;
        container = null;
        template = null;
        nameStyle = rangeStyle = null;
        revision = -1;
    }

    bool Bind(TargetListSelector current)
    {
        Clear();
        container = AccessTools.Field(typeof(TargetListSelector), "container").GetValue(current) as Transform;
        var prefab = AccessTools.Field(typeof(TargetListSelector), "unitPrefab").GetValue(current) as GameObject;
        if (!container || !prefab) return false;
        template = prefab.transform as RectTransform;
        var item = prefab.GetComponent<TargetListSelector_UnitItem>();
        if (!template || !item) return false;
        nameStyle = AccessTools.Field(typeof(TargetListSelector_UnitItem), "unitName").GetValue(item) as TextMeshProUGUI;
        rangeStyle = AccessTools.Field(typeof(TargetListSelector_UnitItem), "unitDist").GetValue(item) as TextMeshProUGUI;
        if (!nameStyle || !rangeStyle) return false;
        selector = current;
        log("Point rows bound to " + container.name);
        return true;
    }

    static TextMeshProUGUI Label(Transform parent, TextMeshProUGUI style, bool right)
    {
        var go = new GameObject(right ? "Range" : "Point", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.font = style.font;
        text.fontStyle = style.fontStyle;
        text.characterSpacing = style.characterSpacing;
        text.fontSizeMax = Mathf.Max(1f, style.fontSize);
        text.fontSizeMin = text.fontSizeMax * .55f;
        text.enableAutoSizing = true;
        text.alignment = right ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(right ? .48f : .03f, 0);
        rect.anchorMax = new Vector2(right ? .97f : .48f, 1);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return text;
    }

    Row CreateRow()
    {
        var go = new GameObject("GPD point", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button), typeof(LayoutElement));
        var row = new Row { Root = go };
        rows.Add(row);
        go.layer = container.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(container, false);
        rect.anchorMin = template.anchorMin;
        rect.anchorMax = template.anchorMax;
        rect.pivot = template.pivot;
        rect.sizeDelta = template.sizeDelta;
        float height = LayoutUtility.GetPreferredHeight(template);
        if (height <= 0) height = template.rect.height;
        var layout = go.GetComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height > 0 ? height : 32f;
        layout.preferredWidth = Mathf.Max(template.rect.width, LayoutUtility.GetPreferredWidth(template));
        layout.flexibleWidth = 1;
        var image = go.GetComponent<Image>();
        image.color = new Color(.03f, .08f, .07f, .65f);
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => deselect(row.Id));
        row.Name = Label(rect, nameStyle, false);
        row.Range = Label(rect, rangeStyle, true);
        return row;
    }

    public void Sync(Points<GlobalPosition> points, Aircraft aircraft)
    {
        var current = TargetListSelector.i;
        if (!current) { Clear(); return; }
        if ((!selector || current != selector || !container || !template) && !Bind(current)) return;
        // RemoveAll destroys every child, including rows outside listItems.
        for (int i = 0; i < rows.Count; i++)
            if (!rows[i].Root || rows[i].Root.transform.parent != container)
            {
                Clear();
                return;
            }
        if (revision == points.Revision && Time.unscaledTime < refresh) return;
        refresh = Time.unscaledTime + .2f;
        revision = points.Revision;
        while (rows.Count < points.Remaining) CreateRow();
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            bool visible = i < points.Remaining;
            row.Root.SetActive(visible);
            if (!visible) continue;
            row.Id = points.SelectionNumber(i);
            row.Name.text = "G" + row.Id.ToString("00");
            row.Name.color = PointMonitor.SelectionColor();
            float range = (points.Selection(i).ToLocalPosition() - aircraft.transform.position).magnitude;
            row.Range.text = UnitConverter.DistanceReading(range);
        }
    }
}
