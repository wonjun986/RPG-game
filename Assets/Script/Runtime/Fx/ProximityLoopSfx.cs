using UnityEngine;

namespace Aethoria.Fx
{
    // 분수 물소리처럼 한 자리에서 계속 나는 소리. 효과음 파일(Resources)을 반복 재생하고,
    // 플레이어(listenerTarget)와의 가로 거리에 따라 크기를 바꾼다: nearDistance 안이면 최대, farDistance 밖이면 0.
    // 파일이 없으면 아무것도 하지 않고 스스로 꺼진다. 크기는 효과음 볼륨 설정을 따른다.
    public class ProximityLoopSfx : MonoBehaviour
    {
        private AudioSource source;
        private Transform listenerTarget;
        private float maxVolume;
        private float nearDistance;
        private float farDistance;

        public void Initialize(string resourcePath, Transform target, float volume, float near, float far)
        {
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null) { enabled = false; return; }

            listenerTarget = target;
            maxVolume = volume;
            nearDistance = near;
            farDistance = Mathf.Max(near + 0.01f, far);

            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = TargetVolume();
            // 여러 개가 같은 순간부터 겹치지 않게 시작 위치를 흩뜨린다.
            source.time = Random.Range(0f, clip.length * 0.9f);
            source.Play();
        }

        private float TargetVolume()
        {
            if (listenerTarget == null) return 0f;
            float distance = Mathf.Abs(listenerTarget.position.x - transform.position.x);
            float t = 1f - Mathf.InverseLerp(nearDistance, farDistance, distance);
            return maxVolume * t * t * Aethoria.Save.GameSettings.SfxVolume;
        }

        private void Update()
        {
            if (source == null) return;
            source.volume = Mathf.MoveTowards(source.volume, TargetVolume(), Time.unscaledDeltaTime * 2f);
        }
    }
}
