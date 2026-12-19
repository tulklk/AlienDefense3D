using AlienDefense.UI.Kit;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Rewards;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.Audio
{
    /// <summary>Menu-side audio wiring done by the app root for each freshly loaded scene (same scoped search the root
    /// already uses for IApplicationServicesReceiver - scene roots only, never a global Find): popup open / close from
    /// the modal queue, bottom-nav tab music (Base has its own track, every other menu tab shares the Main Menu track
    /// and never restarts it), the chest reveal fanfare and the daily reward claim. Sounds only follow events that
    /// fire after the real action succeeded.</summary>
    public static class SceneAudioHooks
    {
        public static void Wire(Scene scene, GalacticAudio audio)
        {
            if (audio == null || !scene.IsValid()) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MenuModalQueue queue in root.GetComponentsInChildren<MenuModalQueue>(true))
                {
                    queue.Opened += _ => audio.Play(AudioIds.UiOpen);
                    queue.Closed += _ => audio.Play(AudioIds.UiClose);
                }

                foreach (MenuShellPresenter shell in root.GetComponentsInChildren<MenuShellPresenter>(true))
                {
                    shell.TabChanged += tab => audio.PlayMusic(tab == MenuTab.Base ? MusicCue.Base : MusicCue.MainMenu);
                }

                foreach (ChestRewardPopupView chest in root.GetComponentsInChildren<ChestRewardPopupView>(true))
                {
                    chest.Shown += () =>
                    {
                        audio.Duck(0.45f, 1.6f);
                        audio.Play(AudioIds.RewardChest);
                    };
                }

                foreach (MainMenuRewardsPresenter rewards in root.GetComponentsInChildren<MainMenuRewardsPresenter>(true))
                {
                    rewards.DailyRewardClaimed += () => audio.Play(AudioIds.RewardCommon);
                }
            }
        }
    }
}
