using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CustomStartPresets
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class Addon : MonoBehaviour
    {
        private PresetStore store;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            GameEvents.OnDifficultySettingsShown.Add(OnShown);
            Debug.Log("[CustomStartPresets] 1.0.3 ready.");
        }

        private void OnDestroy() => GameEvents.OnDifficultySettingsShown.Remove(OnShown);

        private void OnShown(DifficultyOptionsMenu menu)
        {
            try
            {
                var binding = new MenuBinding(menu);
                if (!binding.IsNewGame || menu.GetComponent<PresetPanel>() != null) return;
                var popup = FindObjectsOfType<PopupDialog>().FirstOrDefault(item => item.dialogToDisplay?.name == "GameDifficulty");
                if (popup == null) throw new InvalidOperationException("Stock GameDifficulty popup not found.");
                if (store == null)
                {
                    string path = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/CustomStartPresets/PluginData/presets.xml");
                    store = new PresetStore(path);
                    if (store.Warning.Length > 0) Debug.LogWarning("[CustomStartPresets] " + store.Warning);
                }
                menu.gameObject.AddComponent<PresetPanel>().Initialize(binding, popup, store);
            }
            catch (Exception ex)
            {
                Debug.LogError("[CustomStartPresets] Could not attach to the difficulty dialog: " + ex);
            }
        }
    }

    // React only to an actual click/submit on Custom. Toggle.onValueChanged is
    // also fired by the stock Update when a slider changes: hooking it would
    // silently undo the user's edits.
    public sealed class CustomButtonClick : MonoBehaviour, IPointerClickHandler, ISubmitHandler
    {
        public Action Restore;
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) Restore?.Invoke();
        }
        public void OnSubmit(BaseEventData eventData) => Restore?.Invoke();
    }
}
