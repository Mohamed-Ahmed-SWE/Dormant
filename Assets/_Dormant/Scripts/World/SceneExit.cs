using System.Collections;
using Dormant.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dormant.World
{
    [RequireComponent(typeof(BoxCollider))]
    public class SceneExit : MonoBehaviour
    {
        [SerializeField] string targetScene = "ForgottenShore";
        [SerializeField] bool showEndCard;
        [SerializeField] string message = "To be continued - the Dark City";
        [SerializeField] string titleScene = "Title";
        [SerializeField] float fadeSeconds = 0.65f;

        bool _used;
        GameObject _overlay;
        Image _black;
        Text _label;
        Button _returnButton;

        public void Configure(string nextScene, bool endCard, string cardMessage)
        {
            targetScene = nextScene;
            showEndCard = endCard;
            message = cardMessage;
        }

        void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            BuildOverlay();
            _overlay.SetActive(false);
        }

        void OnTriggerEnter(Collider other)
        {
            if (_used || !IsPlayer(other)) return;
            _used = true;

            if (showEndCard)
            {
                if (GameplayManager.Instance != null)
                {
                    if (!GameplayManager.Instance.TryOpenOverlay(this))
                    {
                        _used = false;
                        return;
                    }
                }
                else Time.timeScale = 0f;
                ShowEndCard();
            }
            else StartCoroutine(LoadTarget());
        }

        static bool IsPlayer(Collider other) =>
            other.CompareTag("Player") || other.transform.root.CompareTag("Player");

        IEnumerator LoadTarget()
        {
            _overlay.SetActive(true);
            _label.text = message;
            _returnButton.gameObject.SetActive(false);
            float duration = Mathf.Max(0.05f, fadeSeconds);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetAlpha(Mathf.Clamp01(t / duration));
                yield return null;
            }
            SetAlpha(1f);

            if (GameSession.Current != null)
            {
                GameSession.Current.sceneName = targetScene;
                if (targetScene == "ForgottenShore")
                    GameSession.Current.chapter2Entered = true;
                GameSession.SaveNow();
            }
            SceneManager.LoadScene(targetScene);
        }

        public bool LoadAfterBossDefeated(string victoryMessage)
        {
            if (_used || showEndCard || string.IsNullOrEmpty(targetScene)) return false;

            _used = true;
            message = victoryMessage;
            StartCoroutine(LoadAfterBossDefeatedRoutine());
            return true;
        }

        IEnumerator LoadAfterBossDefeatedRoutine()
        {
            _overlay.SetActive(true);
            _label.text = message;
            _returnButton.gameObject.SetActive(false);
            SetAlpha(0f);
            yield return new WaitForSecondsRealtime(2f);
            yield return LoadTarget();
        }

        void ShowEndCard()
        {
            _overlay.SetActive(true);
            _label.text = message;
            _returnButton.gameObject.SetActive(true);
            SetAlpha(0.92f);
            if (GameSession.Current != null) GameSession.SaveNow();
        }

        void ReturnToTitle()
        {
            if (GameSession.Current != null) GameSession.SaveNow();
            if (GameplayManager.Instance != null) GameplayManager.Instance.CloseOverlay(this);
            Time.timeScale = 1f;
            SceneManager.LoadScene(titleScene);
        }

        void SetAlpha(float alpha)
        {
            _black.color = new Color(0f, 0f, 0f, alpha);
        }

        void BuildOverlay()
        {
            var canvas = Dormant.UI.UIFactory.CreateCanvas("SceneExitCanvas", 100);
            canvas.transform.SetParent(transform, false);
            _overlay = Dormant.UI.UIFactory.Panel(canvas.transform, "Fade", Color.black).gameObject;
            Dormant.UI.UIFactory.Stretch(Dormant.UI.UIFactory.Rect(_overlay));
            _black = _overlay.GetComponent<Image>();

            _label = Dormant.UI.UIFactory.DisplayLabel(_overlay.transform, "", 48, TextAnchor.MiddleCenter, Dormant.UI.UIFactory.RuneColor);
            Dormant.UI.UIFactory.Place(Dormant.UI.UIFactory.Rect(_label.gameObject), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(1500, 130));

            _returnButton = Dormant.UI.UIFactory.Button(_overlay.transform, "Return to Title", ReturnToTitle, new Vector2(360, 76), 30);
            Dormant.UI.UIFactory.Place(Dormant.UI.UIFactory.Rect(_returnButton.gameObject), new Vector2(0.5f, 0.36f), Vector2.zero, new Vector2(360, 76));
            _returnButton.gameObject.SetActive(false);
        }
    }
}
