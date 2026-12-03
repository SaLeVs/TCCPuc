using System.Collections;
using UnityEngine;

namespace Systems
{
    public class SceneTransition : MonoBehaviour
    {
        [SerializeField] private CanvasGroup fade;

        [Header("Settings")]
        [SerializeField] private float timeToFade = 1f;
        [SerializeField] private bool wantToFadeIn = true;

        public float FadeDuration => timeToFade;
        private Coroutine _currentFade;

        /// <summary>True from the start of a fade out until a fade in replaces it: the screen is going (or is) black.</summary>
        public bool IsFadingOut { get; private set; }

        
        private void Start()
        {
            if (wantToFadeIn)
            {
                PlayFadeIn();
            }
        }

        public void PlayFadeIn()
        {
            StartFade(FadeIn());
        }

        /// <summary>Fade out run by this component itself (it can be switched off after its fade in). Duration below zero = timeToFade.</summary>
        public void PlayFadeOut(float duration = -1f)
        {
            fade.gameObject.SetActive(true);
            StartFade(FadeOut(duration));
        }
        

        private void StartFade(IEnumerator routine)
        {
            if (_currentFade != null)
            {
                StopCoroutine(_currentFade);
            }

            _currentFade = StartCoroutine(routine);
        }

        public IEnumerator FadeOut(float duration = -1f)
        {
            // Leaving the scene: clicks stop here, so nothing is pressed twice on the way out.
            IsFadingOut = true;
            fade.blocksRaycasts = true;

            // From what is on screen: a fade in still running would otherwise flash back to clear.
            float from = fade.alpha;
            float length = duration > 0f ? duration : timeToFade;

            fade.gameObject.SetActive(true);

            float timer = 0f;

            fade.alpha = from;

            while (timer < length)
            {
                timer += Time.deltaTime;

                fade.alpha = Mathf.Lerp(from, 1f, timer / length);

                yield return null;
            }

            fade.alpha = 1f;

            _currentFade = null;
        }

        private IEnumerator FadeIn()
        {
            // Entering: the scene can be used while it clears.
            IsFadingOut = false;
            fade.blocksRaycasts = false;

            fade.gameObject.SetActive(true);

            float timer = 0f;
            fade.alpha = 1f;

            while (timer < timeToFade)
            {
                timer += Time.deltaTime;

                fade.alpha = Mathf.Lerp(1f, 0f, timer / timeToFade);

                yield return null;
            }

            fade.alpha = 0f;

            fade.gameObject.SetActive(false);

            _currentFade = null;
        }
    }
}