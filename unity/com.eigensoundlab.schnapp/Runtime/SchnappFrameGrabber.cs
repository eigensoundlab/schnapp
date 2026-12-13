using System;
using System.Collections;
using UnityEngine;

namespace Eigensoundlab.Schnapp
{
    /// <summary>
    /// Internal helper used by the Schnapp editor tools to grab a finished Game view frame in Play mode.
    /// It lives in the runtime assembly because editor assemblies can't add components to scene objects.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class SchnappFrameGrabber : MonoBehaviour
    {
        /// <summary>
        /// Calls <paramref name="before"/>, waits until the end of the next rendered frame, captures it with
        /// <see cref="ScreenCapture.CaptureScreenshotAsTexture(int)"/>, calls <paramref name="after"/>, then hands
        /// the texture to <paramref name="onFrame"/>, which owns it.
        /// </summary>
        public static void Grab(int superSize, Action before, Action after, Action<Texture2D> onFrame)
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("SchnappFrameGrabber works only in Play mode.");
            var go = new GameObject("Schnapp Frame Grabber") { hideFlags = HideFlags.HideAndDontSave };
            var grabber = go.AddComponent<SchnappFrameGrabber>();
            grabber.StartCoroutine(grabber.Run(Mathf.Max(1, superSize), before, after, onFrame));
        }

        IEnumerator Run(int superSize, Action before, Action after, Action<Texture2D> onFrame)
        {
            Invoke(before);
            yield return new WaitForEndOfFrame();

            Texture2D texture = null;
            try
            {
                texture = ScreenCapture.CaptureScreenshotAsTexture(superSize);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                Invoke(after);
            }

            try
            {
                onFrame?.Invoke(texture);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                Destroy(gameObject);
            }
        }

        static void Invoke(Action action)
        {
            try
            {
                action?.Invoke();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
