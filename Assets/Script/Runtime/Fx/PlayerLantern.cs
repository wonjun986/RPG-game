using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Aethoria.Fx
{
    // 어두운 맵(밤의 어둠의 숲)에서 네크로시아 주변만 은은한 보랏빛으로 밝힌다. 낫에 깃든 영혼 빛 같은 느낌으로,
    // 촛불처럼 아주 조금씩 일렁인다. 맵 전체 밝기는 그대로 두고 빛 하나만 얹는다(배경 색감을 바꾸지 않게).
    // AmbientFx가 맵 분위기를 정할 때 켜고 끈다.
    public class PlayerLantern : MonoBehaviour
    {
        private const float Radius = 4.6f;
        private const float Intensity = 0.42f;
        private static readonly Color LightColor = new Color(0.78f, 0.66f, 1f);

        private Light2D lightSource;
        private float seed;
        private float level;   // 0 = 꺼짐, 1 = 다 켜짐(맵을 옮기면 서서히 켜지고 꺼진다)
        private bool wanted;

        public static void Set(bool on)
        {
            var player = LootFx.Target;
            if (player == null) return;
            var lantern = player.GetComponent<PlayerLantern>();
            if (lantern == null)
            {
                if (!on) return;
                lantern = player.gameObject.AddComponent<PlayerLantern>();
            }
            lantern.wanted = on;
        }

        private void Awake()
        {
            seed = Random.value * 10f;
            lightSource = Aethoria.Bootstrap.SceneLighting.AddPointLight(transform, new Vector3(0f, 1.1f, 0f), LightColor, Radius, 0f);
            lightSource.name = "PlayerLantern";
        }

        private void Update()
        {
            if (lightSource == null) return;
            level = Mathf.MoveTowards(level, wanted ? 1f : 0f, Time.deltaTime / 1.2f);
            // 두 박자의 느린 물결을 겹쳐 규칙적으로 들리지 않게 일렁인다.
            float t = Time.time + seed;
            float flicker = 1f + 0.06f * Mathf.Sin(t * 3.1f) + 0.04f * Mathf.Sin(t * 7.3f + 1.7f);
            lightSource.intensity = Intensity * level * flicker;
            lightSource.pointLightOuterRadius = Radius * (0.97f + 0.03f * Mathf.Sin(t * 1.3f));
            lightSource.enabled = level > 0.001f;
        }
    }
}
