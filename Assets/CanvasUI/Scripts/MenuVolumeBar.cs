using UnityEngine;
using UnityEngine.UI;

namespace BorrowedKey
{
    [ExecuteAlways]
    public sealed class MenuVolumeBar : MonoBehaviour
    {
        [Tooltip("The Slider's Value sets the starting volume for players without a saved setting.")]
        [SerializeField] private Slider volume;
        [SerializeField] private Text percentage;
        [SerializeField] private Button speaker;
        [SerializeField] private GameObject mutedMark;

        private DungeonGame game;

        public int DefaultVolume => Mathf.RoundToInt(volume.value);

        public void Bind(DungeonGame owner)
        {
            game = owner;
            volume.onValueChanged.AddListener(game.SetMasterVolume);
            speaker.onClick.AddListener(game.ToggleSound);
            game.VolumeChanged += Refresh;
            Refresh(game.MasterVolume);
        }

        private void Refresh(int value)
        {
            volume.SetValueWithoutNotify(value);
            percentage.text = value + "%";
            mutedMark.SetActive(value == 0);
        }

#if UNITY_EDITOR
        // Preview the Inspector slider in the scene and in Prefab Mode without touching player settings.
        private void Update()
        {
            if (Application.IsPlaying(gameObject) || !volume || !percentage || !mutedMark) return;
            Refresh(DefaultVolume);
        }
#endif

        private void OnDestroy()
        {
            if (!game) return;
            game.VolumeChanged -= Refresh;
            if (volume) volume.onValueChanged.RemoveListener(game.SetMasterVolume);
            if (speaker) speaker.onClick.RemoveListener(game.ToggleSound);
        }
    }
}
