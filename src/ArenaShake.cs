using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Very small camera kick when an interceptor detonates. It offsets the main camera and
    /// restores its transform afterwards, so it cannot drift the view.
    /// </summary>
    internal class ArenaShake : MonoBehaviour
    {
        static ArenaShake instance;
        public static void Play(float amplitude, float duration)
        {
            var cam = Camera.main;
            if (cam == null)
                return;
            if (instance == null)
            {
                var go = new GameObject("ArenaShake");
                Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<ArenaShake>();
            }

            instance.StartCoroutine(instance.Run(cam, amplitude, duration));
        }

        System.Collections.IEnumerator Run(Camera cam, float amplitude, float duration)
        {
            if (cam == null)
                yield break;
            Transform tr = cam.transform;
            Vector3 basePos = tr.localPosition;
            float t = 0f;
            while (t < duration && tr != null)
            {
                t += Time.deltaTime;
                float k = 1f - (t / duration);
                tr.localPosition = basePos + Random.insideUnitSphere * (amplitude * k);
                yield return null;
            }

            if (tr != null)
                tr.localPosition = basePos;
        }
    }
}
