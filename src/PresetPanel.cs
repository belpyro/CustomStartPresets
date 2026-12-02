using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomStartPresets
{
    public sealed class PresetPanel : MonoBehaviour
    {
        private MenuBinding binding;
        private PopupDialog popup, confirmation;
        private PresetStore store;
        private DialogGUIVerticalLayout toolbar;
        private PresetDropdown dropdown;
        private PresetRecord[] presets = new PresetRecord[0];
        private CustomButtonClick customClick;
        private string selectedId = "", message = "", loadNotice = "";
        private ParameterTree applied;
        private float nextCheck;
        private LayoutElement popupLayout;
        private float originalHeight;
        private PresetRecord Selected => presets.FirstOrDefault(item => item.Id == selectedId);

        public void Initialize(MenuBinding binding, PopupDialog popup, PresetStore store)
        {
            this.binding = binding; this.popup = popup; this.store = store;
            var options = popup.dialogToDisplay.Options;
            var difficultyButtons = options[0].children.OfType<DialogGUIToggleButton>().ToArray();
            if (difficultyButtons.Length != 5) throw new NotSupportedException("Unexpected stock difficulty button layout.");

            dropdown = new PresetDropdown(Choose);
            var save = new DialogGUIButton(Text.SaveAs, OpenSave, 135, 30, false)
                { OptionInteractableCondition = () => !store.ReadOnly && confirmation == null };
            var overwrite = new DialogGUIButton(Text.Overwrite, OpenOverwrite, 125, 30, false)
                { OptionInteractableCondition = () => !store.ReadOnly && Selected != null && confirmation == null };
            var delete = new DialogGUIButton(Text.Delete, OpenDelete, 90, 30, false)
                { OptionInteractableCondition = () => !store.ReadOnly && Selected != null && confirmation == null };
            toolbar = new DialogGUIVerticalLayout(false, false, 3, new RectOffset(4, 4, 3, 5), TextAnchor.UpperLeft,
                new DialogGUIHorizontalLayout(false, false, 5, new RectOffset(), TextAnchor.MiddleLeft,
                    new DialogGUILabel(Text.MyPreset, 85, 30), dropdown, save, overwrite, delete),
                new DialogGUILabel(() => message, 940, 26));

            var layouts = new Stack<Transform>(); layouts.Push(popup.popupWindow.transform);
            toolbar.Create(ref layouts, popup.dialogToDisplay.UISkinDef);
            toolbar.uiItem.name = "CustomStartPresets.Panel";
            toolbar.uiItem.transform.SetSiblingIndex(options[0].uiItem.transform.GetSiblingIndex() + 1);
            popup.dialogToDisplay.Options = options.Take(1).Concat(new[] { toolbar }).Concat(options.Skip(1)).ToArray();
            popupLayout = popup.GetComponent<LayoutElement>();
            if (popupLayout != null)
            {
                originalHeight = popupLayout.preferredHeight;
                if (originalHeight > 0) popupLayout.preferredHeight = originalHeight + 70;
            }

            customClick = difficultyButtons[4].uiItem.AddComponent<CustomButtonClick>();
            customClick.Restore = RestoreLast;
            message = store.Warning.Length > 0 ? store.Warning : Text.Empty;
            Refresh();
            Debug.Log("[CustomStartPresets] Attached to new-game difficulty dialog (" + binding.Mode + ").");
        }

        private void Refresh()
        {
            presets = store.List(binding.Mode);
            if (!presets.Any(item => item.Id == selectedId)) selectedId = "";
            dropdown.Refresh(presets, selectedId);
        }

        private void Choose(int index)
        {
            if (confirmation != null) return;
            if (index <= 0 || index > presets.Length)
            {
                selectedId = ""; applied = null; message = Text.Empty;
                return;
            }
            Load(presets[index - 1]);
        }

        private void RestoreLast()
        {
            if (confirmation != null || binding == null) return;
            var last = store.Find(binding.Mode, store.LastSelected(binding.Mode));
            if (last != null) Load(last);
        }

        private void Load(PresetRecord preset)
        {
            try
            {
                var restored = ParameterCodec.Restore(binding.Parameters, preset.Parameters, out string[] missing);
                // Compute everything before changing the live dialog object.
                var snapshot = ParameterCodec.Capture(restored);
                string warning = missing.Length == 0 ? "" : Text.Pick("Skipped missing sections: ", "Пропущены отсутствующие разделы: ") + String.Join(", ", missing);
                store.Select(binding.Mode, preset.Id);
                binding.Parameters = restored;
                selectedId = preset.Id; applied = snapshot;
                loadNotice = warning;
                message = warning.Length > 0 ? warning : Text.Loaded + ": " + preset.Name + ". " + Text.AllTabs;
                Refresh();
                Debug.Log("[CustomStartPresets] Loaded preset '" + preset.Name + "' for " + binding.Mode + ". " + warning);
            }
            catch (Exception ex) { Fail(ex); Refresh(); }
        }

        private void Update()
        {
            if (binding == null || popup == null || Time.unscaledTime < nextCheck || confirmation != null) return;
            nextCheck = Time.unscaledTime + 0.75f;
            if (selectedId.Length == 0) return;
            try
            {
                if (binding.Parameters.preset != GameParameters.Preset.Custom)
                {
                    selectedId = ""; applied = null; loadNotice = "";
                    message = Text.Empty; Refresh();
                }
                else if (applied != null)
                {
                    bool changed = !Same(applied, ParameterCodec.Capture(binding.Parameters));
                    message = changed ? Text.Dirty : loadNotice.Length > 0 ? loadNotice : Text.Loaded + ": " + Selected?.Name + ". " + Text.AllTabs;
                }
            }
            catch (Exception ex) { Fail(ex); applied = null; }
        }

        private static bool Same(ParameterTree first, ParameterTree second) => first.Name == second.Name &&
            first.Values.SequenceEqual(second.Values) && first.Children.Count == second.Children.Count &&
            first.Children.Zip(second.Children, Same).All(equal => equal);

        private void OpenSave()
        {
            if (confirmation != null || store.ReadOnly) return;
            try
            {
                var snapshot = ParameterCodec.Capture(binding.Parameters);
                string name = Text.NewName, note = Text.AllTabs, overwriteId = "";
                var input = new DialogGUITextInput(name, false, 64, value =>
                {
                    name = value; overwriteId = ""; note = Text.AllTabs; return value;
                }, 400, 30);
                var confirm = new DialogGUIButton(() => overwriteId.Length > 0 ? Text.Overwrite : Text.Save, () =>
                {
                    try
                    {
                        try { PresetStore.ValidateName(name); }
                        catch (ArgumentException) { note = Text.InvalidName; return; }
                        var existing = store.FindByName(binding.Mode, name);
                        if (existing != null && overwriteId != existing.Id)
                        {
                            overwriteId = existing.Id; note = Text.NameExists; return;
                        }
                        PresetRecord saved;
                        if (existing == null) saved = store.SaveAs(binding.Mode, name, snapshot);
                        else
                        {
                            store.Overwrite(binding.Mode, existing.Id, snapshot);
                            saved = store.Find(binding.Mode, existing.Id);
                        }
                        Saved(saved);
                    }
                    catch (Exception ex) { note = Text.Error; Fail(ex); }
                }, 140, 30, false);
                confirmation = Spawn(Text.SaveTitle, new DialogGUIVerticalLayout(
                    input, new DialogGUILabel(() => note, 410, 48),
                    new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(),
                        new DialogGUIButton(Text.Cancel, CloseConfirmation, 100, 30, false), confirm)));
                var field = input.uiItem.GetComponent<TMP_InputField>();
                if (field != null) { field.Select(); field.ActivateInputField(); }
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void OpenOverwrite()
        {
            var selected = Selected;
            if (selected == null || confirmation != null || store.ReadOnly) return;
            try
            {
                var snapshot = ParameterCodec.Capture(binding.Parameters);
                Confirm(Text.OverwriteTitle, Text.Pick("Replace all saved settings in ", "Заменить все настройки в ") + "«" + selected.Name + "»?",
                    Text.Overwrite, () => { store.Overwrite(binding.Mode, selected.Id, snapshot); Saved(store.Find(binding.Mode, selected.Id)); });
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void OpenDelete()
        {
            var selected = Selected;
            if (selected == null || confirmation != null || store.ReadOnly) return;
            Confirm(Text.DeleteTitle, "«" + selected.Name + "»\n" + Text.Pick("Current game settings will be kept.", "Текущие настройки игры сохранятся."),
                Text.Delete, () =>
                {
                    store.Delete(binding.Mode, selected.Id);
                    selectedId = ""; applied = null; message = Text.Empty; loadNotice = "";
                    CloseConfirmation(); Refresh();
                });
        }

        private void Saved(PresetRecord saved)
        {
            binding.Parameters.preset = GameParameters.Preset.Custom;
            selectedId = saved.Id; applied = ParameterCodec.Capture(binding.Parameters); loadNotice = "";
            message = Text.Saved + ": " + saved.Name + ". " + Text.AllTabs;
            CloseConfirmation(); Refresh();
        }

        private void Confirm(string title, string description, string button, Action action)
        {
            confirmation = Spawn(title, new DialogGUIVerticalLayout(
                new DialogGUILabel(description, 410, 60),
                new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(),
                    new DialogGUIButton(Text.Cancel, CloseConfirmation, 100, 30, false),
                    new DialogGUIButton(button, () =>
                    {
                        try { action(); }
                        catch (Exception ex) { Fail(ex); CloseConfirmation(); }
                    }, 140, 30, false))));
        }

        private PopupDialog Spawn(string title, DialogGUIBase content)
        {
            dropdown.Close();
            var skin = popup.dialogToDisplay.UISkinDef;
            var dialog = PopupDialog.SpawnPopupDialog(new MultiOptionDialog("CustomStartPresets.Confirm", "", title,
                skin, new Rect(0.5f, 0.5f, 450, 120), content), false, skin, true, "");
            dialog.OnDismiss = () => { confirmation = null; };
            return dialog;
        }

        private void CloseConfirmation()
        {
            var dialog = confirmation; confirmation = null;
            if (dialog != null) dialog.Dismiss();
        }

        private void Fail(Exception ex)
        {
            message = Text.Error; applied = null;
            Debug.LogError("[CustomStartPresets] " + ex);
        }

        private void OnDestroy()
        {
            CloseConfirmation();
            if (customClick != null) { customClick.Restore = null; Destroy(customClick); }
            if (dropdown != null) dropdown.Close();
            if (popup != null && toolbar != null)
            {
                popup.dialogToDisplay.Options = popup.dialogToDisplay.Options.Where(option => !ReferenceEquals(option, toolbar)).ToArray();
                if (toolbar.uiItem != null) Destroy(toolbar.uiItem);
                if (popupLayout != null && originalHeight > 0) popupLayout.preferredHeight = originalHeight;
            }
        }
    }
}
