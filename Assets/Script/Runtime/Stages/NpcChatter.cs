using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Aethoria.Characters;

namespace Aethoria.Stages
{
    // 마을 NPC 잡담(2026-12-03). 말을 걸지 않아도 NPC 머리 위에 가끔 혼잣말 말풍선이 뜨고, 같은 마을의 NPC끼리
    // 짧게 주고받기도 한다(노아 ↔ 엘리 ↔ 이시스). 말풍선 모양은 "[Z] 대화하기" 안내(InteractPromptStyle)와 같다.
    // 플레이어가 가까이 와서 대화 안내가 뜨거나, 대화·메뉴로 조작이 잠겨 있으면 잡담은 숨는다.
    // 대사 일부는 마을 진행도(VillageMood.Stage)에 따라 바뀐다.
    public class NpcChatter : MonoBehaviour
    {
        private const float BubbleHeight = 2.15f;   // 발밑에서 말풍선까지(대화 안내와 같은 높이)
        private const int WrapChars = 15;

        private static readonly List<NpcChatter> active = new();

        public string Id { get; private set; }
        public bool IsSpeaking => bubbleRoot != null && bubbleRoot.activeSelf;

        private GameObject bubbleRoot;
        private TextMesh text;
        private float hideAt;

        public static NpcChatter Attach(Transform npc, string id)
        {
            var chatter = npc.gameObject.AddComponent<NpcChatter>();
            chatter.Id = id;
            return chatter;
        }

        public static NpcChatter Find(string id)
        {
            foreach (var c in active) if (c != null && c.Id == id) return c;
            return null;
        }

        public static IReadOnlyList<NpcChatter> Active => active;

        private void OnEnable() => active.Add(this);
        private void OnDisable()
        {
            active.Remove(this);
            if (bubbleRoot != null) bubbleRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (bubbleRoot != null) Destroy(bubbleRoot);
        }

        private void Build()
        {
            // NPC 크기 배율을 타지 않게 NPC와 같은 부모 아래에 따로 두고 위치만 따라간다.
            bubbleRoot = new GameObject("ChatterBubble_" + Id);
            bubbleRoot.transform.SetParent(transform.parent, false);
            var textGO = new GameObject("Text");
            textGO.transform.SetParent(bubbleRoot.transform, false);
            text = textGO.AddComponent<TextMesh>();
            text.characterSize = 0.07f;
            text.fontSize = 40;
            text.alignment = TextAlignment.Center;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = new Color(0.96f, 0.93f, 1f);
            text.richText = true;
            InteractPromptStyle.Apply(text);
            textGO.GetComponent<MeshRenderer>().sortingOrder = 49;
            bubbleRoot.SetActive(false);
        }

        // 지금 말풍선을 띄워도 되는지: 이 NPC의 대화 안내가 떠 있거나(플레이어가 바로 옆) 화면 밖이면 안 된다.
        public bool CanSpeak()
        {
            if (IsSpeaking) return false;
            foreach (var prompt in GetComponentsInChildren<InteractPromptStyle>(false)) if (prompt.gameObject.activeInHierarchy) return false;
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(transform.position + Vector3.up * BubbleHeight);
            return v.x > 0.08f && v.x < 0.92f && v.y > 0.05f && v.y < 0.95f;
        }

        public float Say(string line)
        {
            if (bubbleRoot == null) Build();
            text.text = Wrap(line);
            float duration = 2.4f + line.Length * 0.06f;
            hideAt = Time.time + duration;
            Follow();
            bubbleRoot.SetActive(true);
            return duration;
        }

        public void Hush()
        {
            if (bubbleRoot != null) bubbleRoot.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!IsSpeaking) return;
            bool promptShown = false;
            foreach (var prompt in GetComponentsInChildren<InteractPromptStyle>(false))
                if (prompt.gameObject.activeInHierarchy) { promptShown = true; break; }
            if (Time.time >= hideAt || promptShown) { Hush(); return; }
            Follow();
        }

        private void Follow()
        {
            bubbleRoot.transform.position = transform.position + Vector3.up * BubbleHeight;
        }

        // 띄어쓰기 기준으로 WrapChars 글자쯤에서 줄을 바꾼다.
        private static string Wrap(string line)
        {
            if (line.Length <= WrapChars) return line;
            var sb = new System.Text.StringBuilder();
            int lineLength = 0;
            foreach (var word in line.Split(' '))
            {
                if (lineLength > 0 && lineLength + 1 + word.Length > WrapChars)
                {
                    sb.Append('\n');
                    lineLength = 0;
                }
                else if (lineLength > 0)
                {
                    sb.Append(' ');
                    lineLength++;
                }
                sb.Append(word);
                lineLength += word.Length;
            }
            return sb.ToString();
        }
    }

    // 잡담 진행: 몇 초마다 화면에 보이는 NPC 하나가 혼잣말을 하거나, 둘이 주고받는다. 마을을 지을 때 하나 세운다.
    public class VillageChatter : MonoBehaviour
    {
        private CharacterMovement2D playerMovement;
        private float timer;
        private Coroutine exchange;

        public static VillageChatter Begin(Transform parent, Transform player)
        {
            var go = new GameObject("VillageChatter");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<VillageChatter>();
            c.playerMovement = player != null ? player.GetComponent<CharacterMovement2D>() : null;
            c.timer = Random.Range(2.5f, 4.5f);
            return c;
        }

        private bool PlayerBusy => playerMovement != null && playerMovement.IsInputLocked;

        private void Update()
        {
            if (PlayerBusy)
            {
                // 대화·상점·메뉴 중에는 모든 잡담을 거둔다.
                if (exchange != null) { StopCoroutine(exchange); exchange = null; }
                foreach (var c in NpcChatter.Active) if (c != null) c.Hush();
                timer = Mathf.Max(timer, 3f);
                return;
            }
            if (exchange != null) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(6f, 11f);

            // 주고받을 짝이 둘 다 말할 수 있으면 40% 확률로 대화, 아니면 혼잣말.
            if (Random.value < 0.4f)
            {
                var pairs = ChatterLines.Exchanges();
                var pick = pairs[Random.Range(0, pairs.Count)];
                var a = NpcChatter.Find(pick.A);
                var b = NpcChatter.Find(pick.B);
                if (a != null && b != null && a.CanSpeak() && b.CanSpeak())
                {
                    exchange = StartCoroutine(PlayExchange(a, b, pick.Lines));
                    return;
                }
            }

            var speakers = new List<NpcChatter>();
            foreach (var c in NpcChatter.Active) if (c != null && c.CanSpeak()) speakers.Add(c);
            if (speakers.Count == 0) { timer = 2f; return; }
            var speaker = speakers[Random.Range(0, speakers.Count)];
            var lines = ChatterLines.Solo(speaker.Id);
            if (lines.Count > 0) speaker.Say(lines[Random.Range(0, lines.Count)]);
        }

        private IEnumerator PlayExchange(NpcChatter a, NpcChatter b, string[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                var speaker = i % 2 == 0 ? a : b;
                float duration = speaker.Say(lines[i]);
                yield return new WaitForSeconds(Mathf.Min(duration, 2.2f + lines[i].Length * 0.045f));
            }
            exchange = null;
        }
    }

    // 잡담 대사. 노아(존댓말, 상냥한 상인) · 엘리(반말, 시원시원한 대장장이) · 이시스(말수 적고 차가운 교관) · 릴리(반말, 발랄한 도감지기).
    public static class ChatterLines
    {
        public struct Exchange
        {
            public string A, B;
            public string[] Lines; // A, B, A, B … 차례
        }

        public static List<string> Solo(string id)
        {
            int stage = VillageMood.Stage;
            var list = new List<string>();
            switch (id)
            {
                case "noa":
                    list.AddRange(new[]
                    {
                        "오늘은 손님이 좀 오시려나…",
                        "포션 재고가… 하나, 둘, 셋…",
                        "장부 정리는 언제 해도 귀찮다니까요.",
                        "분수 소리를 들으면 마음이 편해져요.",
                    });
                    if (stage >= 1) list.Add("우두머리를 쓰러뜨린 분이 우리 가게 단골이라니!");
                    if (stage >= 3) list.Add("축제 기념 할인… 해 볼까요?");
                    break;
                case "elly":
                    list.AddRange(new[]
                    {
                        "흠, 오늘은 불이 잘 붙네.",
                        "이 망치도 슬슬 손볼 때가 됐나…",
                        "좋은 광석 어디 없나~",
                        "땀 흘린 뒤에 마시는 물이 최고야!",
                    });
                    if (stage >= 2) list.Add("요즘 칼 갈아 달라는 사람이 부쩍 늘었어.");
                    if (stage >= 3) list.Add("축제 장식, 내가 철로 하나 만들어 볼까?");
                    break;
                case "isis":
                    list.AddRange(new[]
                    {
                        "…….",
                        "…기술은 하루아침에 늘지 않아.",
                        "…연습장 바닥, 또 갈아야겠군.",
                        "…시끄럽군.",
                    });
                    if (stage >= 2) list.Add("…그 녀석, 생각보다 제법이야.");
                    if (stage >= 3) list.Add("…축제라. 나쁘지 않아.");
                    break;
                case "lily":
                    list.AddRange(new[]
                    {
                        "다음 도감 페이지엔 누가 들어올까~",
                        "비둘기들아, 오늘도 안녕!",
                        "흥얼흥얼~ 리듬 대결 하고 싶다!",
                        "꽃잎이 너무 예쁘게 날린다…",
                    });
                    if (stage >= 1) list.Add("우두머리 페이지는 특별히 크게 그려 둬야지!");
                    if (stage >= 3) list.Add("불꽃놀이 또 터졌다! 봤어 봤어?");
                    break;
            }
            return list;
        }

        public static List<Exchange> Exchanges()
        {
            int stage = VillageMood.Stage;
            var list = new List<Exchange>
            {
                new Exchange { A = "noa", B = "elly", Lines = new[] { "엘리 씨, 포션 상자 고정쇠 좀 봐 주실래요?", "또 부러뜨렸어? 이따 들고 와!" } },
                new Exchange { A = "elly", B = "noa", Lines = new[] { "노아! 점심 뭐 먹을 거야?", "어제 남은 빵이요…", "또 빵이야? 내가 고기 사 줄게!" } },
                new Exchange { A = "noa", B = "isis", Lines = new[] { "이시스 씨, 오늘도 연습하세요?", "…늘 하지." } },
                new Exchange { A = "elly", B = "isis", Lines = new[] { "이시스, 연습용 목검 새로 깎아 놨어!", "…고맙군. 이번엔 안 부러뜨리지." } },
            };
            if (stage >= 1)
                list.Add(new Exchange { A = "noa", B = "elly", Lines = new[] { "그분이 또 우두머리를 쓰러뜨렸대요!", "역시! 내 강화가 한몫했지!" } });
            if (stage >= 3)
                list.Add(new Exchange { A = "elly", B = "isis", Lines = new[] { "이시스! 축제인데 같이 한잔 어때?", "……한 잔만이다." } });
            return list;
        }
    }
}
