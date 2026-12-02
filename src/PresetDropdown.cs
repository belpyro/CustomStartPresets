using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomStartPresets
{
    // The game ships TMP_Dropdown but no DialogGUI wrapper for it. Reuse its
    // skinned button and toggle prefabs, including their fonts and ZTheme assets.
    internal sealed class PresetDropdown : DialogGUIBase
    {
        private readonly Action<int> choose;
        private KspPresetDropdown dropdown;
        private IReadOnlyList<PresetRecord> pendingPresets;
        private string pendingSelected;
        private float diagnosticAt = -1;
        public PresetDropdown(Action<int> choose) : base()
        {
            this.choose = choose;
            width = 340; height = 30;
        }

        public override GameObject Create(ref Stack<Transform> layouts, UISkinDef skin)
        {
            var button = new DialogGUIButton(Text.Choose, Open, width, height, false);
            uiItem = button.Create(ref layouts, skin);
            uiItem.name = "CustomStartPresets.Dropdown";
            var caption = uiItem.GetComponentInChildren<TextMeshProUGUI>();
            caption.richText = false;
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.enableWordWrapping = false;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            caption.margin = new Vector4(8, 0, 27, 0);

            // Keep the original Button for its stock visual and keyboard behavior.
            // The child Selectable owns the popup/template, not the raycast target.
            var host = Rect("DropdownController", uiItem.transform);
            Stretch(host, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dropdown = host.gameObject.AddComponent<KspPresetDropdown>();
            dropdown.transition = Selectable.Transition.None;
            dropdown.navigation = new Navigation { mode = Navigation.Mode.None };
            dropdown.captionText = caption;

            var arrow = Rect("Arrow", uiItem.transform);
            Stretch(arrow, new Vector2(1, 0), Vector2.one, new Vector2(-27, 0), Vector2.zero);
            var arrowText = arrow.gameObject.AddComponent<TextMeshProUGUI>();
            SetUpTextObject(arrowText, "▼", skin.label, skin, false);
            arrowText.alignment = TextAlignmentOptions.Center;
            arrowText.raycastTarget = false;

            var template = Rect("Template", host);
            template.anchorMin = new Vector2(0, 0);
            template.anchorMax = new Vector2(1, 0);
            template.pivot = new Vector2(0.5f, 1);
            template.anchoredPosition = Vector2.zero;
            template.sizeDelta = new Vector2(0, 190);
            var background = template.gameObject.AddComponent<Image>();
            background.sprite = skin.window.normal.background;
            background.type = Image.Type.Sliced;
            background.color = Color.white;

            var viewport = Rect("Viewport", template);
            Stretch(viewport, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0, 32);

            var itemLayouts = new Stack<Transform>(); itemLayouts.Push(content);
            var item = new DialogGUIToggleButton(false, "Preset", _ => { }, width - 8, 30);
            var itemObject = item.Create(ref itemLayouts, skin);
            itemObject.name = "Item";
            var itemRect = (RectTransform)itemObject.transform;
            itemRect.anchorMin = new Vector2(0, 1); itemRect.anchorMax = Vector2.one;
            itemRect.pivot = new Vector2(0.5f, 1); itemRect.anchoredPosition = Vector2.zero;
            itemRect.sizeDelta = new Vector2(0, 30);
            var itemText = itemObject.GetComponentInChildren<TextMeshProUGUI>();
            itemText.richText = false; itemText.alignment = TextAlignmentOptions.MidlineLeft;
            itemText.enableWordWrapping = false; itemText.overflowMode = TextOverflowModes.Ellipsis;
            itemText.margin = new Vector4(8, 0, 8, 0);
            // Discard the DialogGUI toggle delegate on the template: TMP owns items.
            item.toggle.onValueChanged.RemoveAllListeners();

            var scroll = template.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 22;
            dropdown.template = template; dropdown.itemText = itemText;
            dropdown.onItemSelected.AddListener(index => choose(index));
            template.gameObject.SetActive(false);
            return base.Create(ref layouts, skin);
        }

        public void Refresh(IReadOnlyList<PresetRecord> presets, string selectedId)
        {
            if (dropdown == null) return;
            // KSP invokes onItemSelected before finishing its own selection and
            // Hide. Do not rebuild options or start a second Hide coroutine from
            // inside that callback. Apply the refresh after TMP closes the list.
            if (dropdown.IsExpanded)
            {
                pendingPresets = new List<PresetRecord>(presets);
                pendingSelected = selectedId;
                return;
            }
            var options = new List<string> { Text.Choose };
            int selected = 0;
            for (int i = 0; i < presets.Count; i++)
            {
                options.Add(presets[i].Name);
                if (presets[i].Id == selectedId) selected = i + 1;
            }
            // onItemSelected runs for explicit choices, including choosing the
            // already selected item. Programmatic Refresh does not restore presets.
            dropdown.ClearOptions(); dropdown.AddOptions(options);
            dropdown.value = selected; dropdown.RefreshShownValue();
        }

        private void Open()
        {
            if (dropdown == null) return;
            try
            {
                dropdown.ShowInPopupLayer();
                Debug.Log("[CustomStartPresets] Preset list " + (dropdown.IsExpanded ? "opened" : "did not open") +
                    ": options=" + dropdown.options.Count + ", UI layer=" + uiItem.layer +
                    ", template layer=" + dropdown.template.gameObject.layer + ".");
                diagnosticAt = Time.unscaledTime + 0.25f;
            }
            catch (Exception ex) { Debug.LogError("[CustomStartPresets] Could not open the preset list: " + ex); }
        }

        public override void Update()
        {
            base.Update();
            if (diagnosticAt >= 0 && Time.unscaledTime >= diagnosticAt)
            {
                diagnosticAt = -1;
                Debug.Log("[CustomStartPresets] " + dropdown.DescribeList());
            }
            if (pendingPresets == null || dropdown == null || dropdown.IsExpanded) return;
            var next = pendingPresets; string selected = pendingSelected;
            pendingPresets = null;
            Refresh(next, selected);
        }

        public void Close() { if (dropdown != null) dropdown.Hide(); }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            // SetParent does not inherit the parent's layer. KSP renders and
            // raycasts its UI on a separate layer; leaving new objects on
            // Default can hide the list/background/arrow from its UI camera.
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
        }
    }

    // TMP's default implementation creates a sorting canvas at order 30000 and
    // leaves the list under the button. KSP's popup canvas/masks are independent
    // of that default. Host the expanded list beside the stock popup windows,
    // preserving its on-screen position and their canvas sorting layer.
    internal sealed class KspPresetDropdown : TMP_Dropdown
    {
        private GameObject listObject;
        private GameObject blockerObject;
        private Canvas popupCanvas;

        public void ShowInPopupLayer()
        {
            var parent = PopupDialogController.PopupDialogCanvas;
            popupCanvas = GetComponentInParent<Canvas>();
            if (popupCanvas == null && parent != null) popupCanvas = parent.GetComponentInParent<Canvas>();
            base.Show();
            if (listObject == null || popupCanvas == null) return;
            listObject.transform.SetParent(parent != null ? parent : popupCanvas.transform, true);
            listObject.transform.SetAsLastSibling();
            var layout = listObject.GetComponent<LayoutElement>();
            if (layout == null) layout = listObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
        }

        protected override GameObject CreateDropdownList(GameObject template)
        {
            listObject = base.CreateDropdownList(template);
            SetLayer(listObject.transform, gameObject.layer);
            var canvas = listObject.GetComponent<Canvas>();
            if (canvas != null && popupCanvas != null)
            {
                canvas.overrideSorting = true;
                canvas.sortingLayerID = popupCanvas.sortingLayerID;
                canvas.sortingOrder = Mathf.Clamp(popupCanvas.sortingOrder + 2, -32768, 32767);
                canvas.worldCamera = popupCanvas.worldCamera;
            }
            return listObject;
        }

        protected override GameObject CreateBlocker(Canvas rootCanvas)
        {
            blockerObject = base.CreateBlocker(rootCanvas);
            // TMP constructs this GameObject from scratch, so it does not
            // inherit the layer assigned to the template by our Rect helper.
            SetLayer(blockerObject.transform, gameObject.layer);
            return blockerObject;
        }

        protected override void DestroyBlocker(GameObject blocker)
        {
            if (blockerObject == blocker) blockerObject = null;
            base.DestroyBlocker(blocker);
        }

        protected override void DestroyDropdownList(GameObject dropdownList)
        {
            if (listObject == dropdownList) listObject = null;
            base.DestroyDropdownList(dropdownList);
        }

        protected override void OnDestroy()
        {
            // The list is outside the button's hierarchy, and Hide's delayed
            // coroutine cannot finish after the owner dialog is destroyed.
            if (listObject != null) Destroy(listObject);
            if (blockerObject != null) Destroy(blockerObject);
            base.OnDestroy();
        }

        public string DescribeList()
        {
            if (listObject == null) return "Preset list is closed.";
            var rect = listObject.GetComponent<RectTransform>();
            var canvas = listObject.GetComponent<Canvas>();
            var group = listObject.GetComponent<CanvasGroup>();
            return "Preset list state: active=" + listObject.activeInHierarchy + ", size=" + rect.rect.size +
                ", position=" + rect.position + ", parent=" + listObject.transform.parent.name +
                ", layer=" + listObject.layer + ", sortingLayer=" + (canvas != null ? canvas.sortingLayerID.ToString() : "none") +
                ", order=" + (canvas != null ? canvas.sortingOrder.ToString() : "none") +
                ", alpha=" + (group != null ? group.alpha.ToString() : "none") + ".";
        }

        private static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++) SetLayer(root.GetChild(i), layer);
        }
    }
}
