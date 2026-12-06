using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Aethoria.Characters;
using Aethoria.Save;

namespace Aethoria.UI
{
    // 화면 좌상단에 플레이어 HUD 프레임(초상화 + HP/MP 칸 + Q/W/E/A/S/D/R 스킬 슬롯이 한 장에 그려진 아트)을 띄우고,
    // 그 칸들에 HP/MP 채우기와 스킬 그림·쿨타임 오버레이를 얹는다. 그 아래에 EXP/골드(코드로 그린 막대)를 둔다.
    public class PlayerHUD : MonoBehaviour
    {
        // PlayerHUD.png(고딕 퍼플 빈 스킬 슬롯 HUD) 원본 캔버스는 2172x724(정확히 3:1)라서, 화면에 그릴 때도
        // 같은 비율로 맞춰야 안의 HP/MP 칸·스킬 슬롯 좌표(아래 앵커 값들)가 어긋나지 않는다.
        // 기준 해상도(1280x720)에서 예전 스킬 프레임과 같은 폭(보스 체력바는 화면 아래 가운데로 옮겼다).
        private const float HudFrameWidth = 480f;
        private const float HudFrameHeight = HudFrameWidth / 3f;
        // HUD 프레임과 그 아래 EXP/골드 사이 간격.
        private const float BottomGap = 6f;

        // 아래 앵커 좌표들은 PlayerHUD.png 안에 그려진 칸 테두리 안쪽의 픽셀 위치(2172x724 기준)를 이미지 크기로 나눈 비율이다
        // (y는 아래에서부터). HP 칸 x 623~1805 / y 191~231, MP 칸 x 613~1786 / y 261~299.
        private static readonly Vector2 HpBarMin = new(0.2868f, 0.6796f);
        private static readonly Vector2 HpBarMax = new(0.8315f, 0.7362f);
        private static readonly Vector2 MpBarMin = new(0.2822f, 0.5856f);
        private static readonly Vector2 MpBarMax = new(0.8227f, 0.6395f);

        // 스킬 슬롯: 아트에 적힌 순서(Q W E A S D)대로 y 361~517, R은 오른쪽 큰 슬롯(x 1790~2020 / y 345~495).
        private static readonly (string key, float xMin, float xMax, float yMin, float yMax)[] SkillSlots =
        {
            ("Q", 0.2086f, 0.2993f, 0.2845f, 0.5014f),
            ("W", 0.3117f, 0.4010f, 0.2845f, 0.5014f),
            ("E", 0.4121f, 0.5014f, 0.2845f, 0.5014f),
            ("A", 0.5124f, 0.6013f, 0.2845f, 0.5014f),
            ("S", 0.6119f, 0.6998f, 0.2845f, 0.5014f),
            ("D", 0.7113f, 0.8006f, 0.2845f, 0.5014f),
            ("ULT", 0.8241f, 0.9300f, 0.3163f, 0.5235f),
        };

        private Character target;
        private Image hpFill;
        private Image mpFill;
        private Image expFill;
        private Text hpLabel;
        private Text mpLabel;
        private Text expLabel;
        private Text levelLabel;
        private Text goldLabel;
        // 레벨/경험치 틀은 마을(안전 지역)에서만 보인다. 숨기면 그 아래 골드 줄을 틀 자리로 끌어올린다.
        private static PlayerHUD instance;
        private GameObject expFrameObject;
        private RectTransform statusPanel;
        private readonly List<(RectTransform rect, Vector2 basePos)> goldRow = new();
        private bool levelVisible = true;

        // 아이콘마다 "쿨타임 진행률(0=바로 사용 가능, 1=방금 씀)"을 구하는 함수만 따로 들고 있고,
        // 매 프레임 그 값을 오버레이 채우기/라벨 밝기에 그대로 반영한다.
        private readonly List<(Image overlay, Text label, Func<float> cooldownRatio, Text countdown, Func<float> remainingSeconds, Image icon, string key)> skillIcons = new();
        // 아직 익히지 않은 스킬(SkillBook)은 칸을 어둡게 덮고 필요한 레벨을 적는다.
        private SkillBook skillBook;

        public static void SetLevelVisible(bool visible)
        {
            if (instance == null || instance.expFrameObject == null || instance.levelVisible == visible) return;
            instance.levelVisible = visible;
            instance.expFrameObject.SetActive(visible);
            float lift = visible ? 0f : ExpFrameHeight + 4f;
            foreach (var (rect, basePos) in instance.goldRow)
                if (rect != null) rect.anchoredPosition = basePos + new Vector2(0f, lift);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            KeyBindings.Changed -= RefreshKeyBadges;
        }

        public void Initialize(Character character)
        {
            instance = this;
            target = character;
            skillBook = character.GetComponent<SkillBook>();
            var frameRect = CreateArtFrame("PlayerHudFrame", "UI/HUD/PlayerHUD", new Vector2(16f, -16f), HudFrameWidth, HudFrameHeight);
            BuildBars(frameRect);
            BuildSkillIcons(frameRect, character);
        }

        private void BuildBars(RectTransform frameRect)
        {
            hpFill = CreateArtBar(frameRect, HpBarMin, HpBarMax, new Color(0.85f, 0.15f, 0.2f), out hpLabel);
            HealthBarTrail.Attach(hpFill);
            mpFill = CreateArtBar(frameRect, MpBarMin, MpBarMax, new Color(0.35f, 0.55f, 0.95f), out mpLabel);

            // HUD 프레임 바로 아래에 배치한다.
            float belowBothFrames = -16f - HudFrameHeight - BottomGap;
            var root = new GameObject("StatusPanel", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            var rootRect = (RectTransform)root.transform;
            rootRect.anchorMin = new Vector2(0f, 1f);
            rootRect.anchorMax = new Vector2(0f, 1f);
            rootRect.pivot = new Vector2(0f, 1f);
            rootRect.anchoredPosition = new Vector2(16f, belowBothFrames);
            rootRect.sizeDelta = new Vector2(ExpFrameWidth, ExpFrameHeight + 30f);

            BuildExpFrame(rootRect);
            int before = rootRect.childCount;
            goldLabel = CreateGoldRow(rootRect, -ExpFrameHeight - 4f);
            statusPanel = rootRect;
            for (int i = before; i < rootRect.childCount; i++)
            {
                var child = (RectTransform)rootRect.GetChild(i);
                goldRow.Add((child, child.anchoredPosition));
            }
        }

        // 레벨/경험치 틀(UI/LevelExpBar — Sprite/UI/HUD/보라색 판타지 RPG 경험치 바 UI에서 투명 여백을 잘라낸 2081x533).
        // 왼쪽 월계관 안 "LV" 아래에 레벨 숫자, 오른쪽 "EXP" 옆에 현재/필요 경험치, 그 아래 홈에 채우기 바를 얹는다.
        private const float ExpArtWidth = 2081f;
        private const float ExpArtHeight = 533f;
        private const float ExpFrameWidth = 300f;
        private const float ExpFrameHeight = ExpFrameWidth * ExpArtHeight / ExpArtWidth;

        private void BuildExpFrame(RectTransform parent)
        {
            var frame = CreateArtFrame("LevelExpFrame", "UI/HUD/LevelExpBar", Vector2.zero, ExpFrameWidth, ExpFrameHeight);
            frame.SetParent(parent, false);
            expFrameObject = frame.gameObject;

            var fillRect = ExpArtRect(frame, "EXP_Fill", 750f, 277f, 1811f, 323f, typeof(Image));
            expFill = fillRect.GetComponent<Image>();
            expFill.UseAsFilled();
            expFill.color = new Color(0.78f, 0.45f, 0.98f);
            expFill.type = Image.Type.Filled;
            expFill.fillMethod = Image.FillMethod.Horizontal;
            expFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            expFill.raycastTarget = false;

            levelLabel = ExpArtText(frame, "Level", 287f, 234f, 607f, 354f, 17, TextAnchor.MiddleCenter);
            expLabel = ExpArtText(frame, "EXP_Text", 955f, 169f, 1823f, 235f, 11, TextAnchor.MiddleRight);
        }

        // 틀 그림 픽셀(왼쪽 위 x0,y0 ~ 오른쪽 아래 x1,y1) 자리에 요소를 만든다.
        private static RectTransform ExpArtRect(RectTransform frame, string name, float x0, float y0, float x1, float y1, params Type[] components)
        {
            var types = new Type[components.Length + 1];
            types[0] = typeof(RectTransform);
            components.CopyTo(types, 1);
            var rect = (RectTransform)new GameObject(name, types).transform;
            rect.SetParent(frame, false);
            rect.anchorMin = new Vector2(x0 / ExpArtWidth, 1f - y1 / ExpArtHeight);
            rect.anchorMax = new Vector2(x1 / ExpArtWidth, 1f - y0 / ExpArtHeight);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Text ExpArtText(RectTransform frame, string name, float x0, float y0, float x1, float y1, int fontSize, TextAnchor alignment)
        {
            var text = ExpArtRect(frame, name, x0, y0, x1, y1, typeof(Text)).GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = new Color(0.97f, 0.9f, 1f);
            text.raycastTarget = false;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);
            return text;
        }

        // PlayerHUD.png를 원본 비율(3:1) 그대로 좌상단에 띄우는 배경 프레임.
        // RawImage를 쓰는 이유는 Resources.Load<Texture2D>가 스프라이트 슬라이스 모드에 상관없이
        // 항상 원본 텍스처를 그대로 불러오기 때문이다(TitleScreenUI의 BuildBackground와 같은 방식).
        private RectTransform CreateArtFrame(string name, string resourcesPath, Vector2 anchoredPosition, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(width, height);

            var image = go.GetComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>(resourcesPath);
            image.raycastTarget = false;
            return rect;
        }

        // 프레임 아트 안에 이미 뚫려 있는 검은 게이지 칸(anchorMin~anchorMax, 프레임 크기 대비 비율)에
        // 맞춰 채우기 바를 얹는다. 배경/테두리는 아트가 담당하므로 여기서는 색 채우기만 그린다.
        private Image CreateArtBar(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Color fillColor, out Text text)
        {
            var fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            var fillRect = (RectTransform)fillGO.transform;
            fillRect.SetParent(parent, false);
            fillRect.anchorMin = anchorMin;
            fillRect.anchorMax = anchorMax;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fillImage = fillGO.GetComponent<Image>();
            fillImage.UseAsFilled();
            fillImage.color = fillColor;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;

            var textGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var textRect = (RectTransform)textGO.transform;
            textRect.SetParent(parent, false);
            textRect.anchorMin = anchorMin;
            textRect.anchorMax = anchorMax;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            text = textGO.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            // HUD 아트의 HP/MP 칸이 얇아서(약 9px) 작은 글씨를 칸 위아래로 살짝 넘치게 두고, 외곽선으로 읽히게 한다.
            text.fontSize = 11;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            var outline = textGO.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1f, -1f);

            return fillImage;
        }

        // 골드는 막대가 아니라 주머니 아이콘 + 숫자로 보여준다(찰 수 있는 상한이 없어서 막대와 안 맞음).
        private Text CreateGoldRow(RectTransform parent, float yOffset)
        {
            const float iconSize = 20f;

            var iconGO = new GameObject("Gold_Icon", typeof(RectTransform), typeof(Image));
            var iconRect = (RectTransform)iconGO.transform;
            iconRect.SetParent(parent, false);
            iconRect.anchorMin = new Vector2(0f, 1f);
            iconRect.anchorMax = new Vector2(0f, 1f);
            iconRect.pivot = new Vector2(0f, 1f);
            iconRect.anchoredPosition = new Vector2(0f, yOffset);
            iconRect.sizeDelta = new Vector2(iconSize, iconSize);
            var iconImage = iconGO.GetComponent<Image>();
            iconImage.sprite = Resources.Load<Sprite>("UI/HUD/Money");
            iconImage.preserveAspect = true;

            var textGO = new GameObject("Gold_Text", typeof(RectTransform), typeof(Text));
            var textRect = (RectTransform)textGO.transform;
            textRect.SetParent(parent, false);
            textRect.anchorMin = new Vector2(0f, 1f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 1f);
            textRect.anchoredPosition = new Vector2(iconSize + 6f, yOffset - 2f);
            textRect.sizeDelta = new Vector2(180f, iconSize);

            var text = textGO.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 16;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = new Color(1f, 0.85f, 0.3f);
            return text;
        }

        // HUD 프레임 안의 Q/W/E/A/S/D/R 슬롯 자리에 맞춰 쿨타임이 있는 스킬 그림을 얹는다.
        // Dash(Shift)는 쿨타임이 짧아 따로 표시하지 않는다.
        private void BuildSkillIcons(RectTransform skillFrameRect, Character character)
        {
            foreach (var (key, xMin, xMax, yMin, yMax) in SkillSlots)
            {
                var anchorMin = new Vector2(xMin, yMin);
                var anchorMax = new Vector2(xMax, yMax);
                AddKeyBadge(skillFrameRect, (xMin + xMax) / 2f, key);

                switch (key)
                {
                    case "A":
                        var a = character.GetComponent<CharacterSkillA>();
                        // A는 충전식이라 충전이 남아 있으면 바로 쓸 수 있다. 숫자는 충전을 다 써서 못 쓸 때만 다음 충전까지 남은 초를 보여준다.
                        if (a != null) AddSlotIcon(skillFrameRect, anchorMin, anchorMax, "A", () => a.MaxCharges > 0 ? 1f - (float)a.CurrentCharges / a.MaxCharges : 0f, () => a.CurrentCharges > 0 ? 0f : a.RechargeRemaining);
                        break;
                    case "S":
                        var s = character.GetComponent<CharacterSkillS>();
                        if (s != null) AddSlotIcon(skillFrameRect, anchorMin, anchorMax, "S", () => Ratio(s.CooldownRemaining, s.Cooldown), () => s.CooldownRemaining);
                        break;
                    case "D":
                        var d = character.GetComponent<CharacterSkillD>();
                        if (d != null) AddSlotIcon(skillFrameRect, anchorMin, anchorMax, "D", () => Ratio(d.CooldownRemaining, d.Cooldown), () => d.CooldownRemaining);
                        break;
                    case "Q":
                        var q = character.GetComponent<CharacterSkillQ>();
                        if (q != null) AddSlotIcon(skillFrameRect, anchorMin, anchorMax, "Q", () => Ratio(q.CooldownRemaining, q.Cooldown), () => q.CooldownRemaining);
                        break;
                    case "W":
                        var w = character.GetComponent<CharacterSkillW>();
                        if (w != null) AddSlotIcon(skillFrameRect, anchorMin, anchorMax, "W", () => Ratio(w.CooldownRemaining, w.Cooldown), () => w.CooldownRemaining);
                        break;
                    case "E":
                        var e = character.GetComponent<CharacterSkillE>();
                        if (e != null) AddSlotIcon(skillFrameRect, anchorMin, anchorMax, "E", () => Ratio(e.CooldownRemaining, e.Cooldown), () => e.CooldownRemaining);
                        break;
                    case "ULT":
                        var r = character.GetComponent<CharacterSkillR>();
                        if (r != null) AddSlotIcon(skillFrameRect, anchorMin, anchorMax, "R", () => Ratio(r.CooldownRemaining, r.Cooldown), () => r.CooldownRemaining);
                        break;
                }
            }
        }

        // 슬롯 아래 작은 판에 그려진 키 글자(Q W E A S D R)는 그림이라, 키를 바꾼 슬롯만 그 위에 새 키 글자 판을 덮는다.
        private const float KeyBadgeCenterY = 0.243f;
        private static readonly Vector2 KeyBadgeSize = new(0.03f, 0.05f);
        private readonly List<(GameObject go, Text text, GameAction action)> keyBadges = new();

        private void AddKeyBadge(RectTransform frame, float centerX, string slot)
        {
            GameAction action = slot switch
            {
                "Q" => GameAction.SkillQ, "W" => GameAction.SkillW, "E" => GameAction.SkillE,
                "A" => GameAction.SkillA, "S" => GameAction.SkillS, "D" => GameAction.SkillD, _ => GameAction.SkillR,
            };
            var go = new GameObject(slot + "_KeyBadge", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(frame, false);
            rect.anchorMin = new Vector2(centerX - KeyBadgeSize.x / 2f, KeyBadgeCenterY - KeyBadgeSize.y / 2f);
            rect.anchorMax = new Vector2(centerX + KeyBadgeSize.x / 2f, KeyBadgeCenterY + KeyBadgeSize.y / 2f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var plate = go.GetComponent<Image>();
            plate.color = new Color(0.17f, 0.1f, 0.19f, 1f);   // 판 안쪽 색
            plate.raycastTarget = false;

            var textGo = new GameObject("Key", typeof(RectTransform), typeof(Text));
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(rect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(-6f, -2f);
            textRect.offsetMax = new Vector2(6f, 2f);
            var text = textGo.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.93f, 0.85f, 1f);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 6;
            text.resizeTextMaxSize = 13;
            text.raycastTarget = false;
            keyBadges.Add((go, text, action));
            if (keyBadges.Count == 1) KeyBindings.Changed += RefreshKeyBadges;
            RefreshKeyBadges();
        }

        private void RefreshKeyBadges()
        {
            foreach (var (go, text, action) in keyBadges)
            {
                if (go == null) continue;
                bool changed = !KeyBindings.IsDefault(action);
                go.SetActive(changed);
                if (changed) text.text = KeyBindings.Label(action);
            }
        }

        // 아이콘 전체를 덮는 초 단위 쿨타임 숫자 텍스트(검은 외곽선을 둘러 밝은/어두운 아이콘 위에서도 읽히게 한다).
        private static Text CreateCountdownText(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject("Countdown", typeof(RectTransform), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 18;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            return text;
        }

        // Assets/Resources/Art/UI/SkillSlotArt 아래의 스킬별 그림을 HUD 프레임의 슬롯 자리에 꽉 차게
        // 얹고, 그 위에 쿨타임 오버레이만 따로 그린다(슬롯 테두리와 글자는 프레임 아트에 이미 그려져 있다).
        private void AddSlotIcon(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, string label, Func<float> cooldownRatio, Func<float> remainingSeconds)
        {
            var iconGO = new GameObject(label + "_Icon", typeof(RectTransform), typeof(Image));
            var iconRect = (RectTransform)iconGO.transform;
            iconRect.SetParent(parent, false);
            iconRect.anchorMin = anchorMin;
            iconRect.anchorMax = anchorMax;
            iconRect.offsetMin = new Vector2(1f, 1f);
            iconRect.offsetMax = new Vector2(-1f, -1f);
            var iconImage = iconGO.GetComponent<Image>();
            iconImage.sprite = LoadSkillIcon(label);
            iconImage.color = Color.white;
            iconImage.raycastTarget = false;

            var overlayGO = new GameObject(label + "_Overlay", typeof(RectTransform), typeof(Image));
            var overlayRect = (RectTransform)overlayGO.transform;
            overlayRect.SetParent(parent, false);
            overlayRect.anchorMin = anchorMin;
            overlayRect.anchorMax = anchorMax;
            overlayRect.offsetMin = new Vector2(1f, 1f);
            overlayRect.offsetMax = new Vector2(-1f, -1f);
            var overlay = overlayGO.GetComponent<Image>();
            overlay.UseAsFilled();
            overlay.raycastTarget = false;
            overlay.type = Image.Type.Filled;
            overlay.fillMethod = Image.FillMethod.Vertical;
            overlay.fillOrigin = (int)Image.OriginVertical.Bottom;
            overlay.color = new Color(0f, 0f, 0f, 0.75f);
            overlay.fillAmount = 0f;

            Text countdown = remainingSeconds != null ? CreateCountdownText(parent, anchorMin, anchorMax) : null;

            // 쿨타임이 끝나는 순간 슬롯 위에 잠깐 번쩍이는 흰 빛(평소엔 투명).
            var flashGO = new GameObject(label + "_ReadyFlash", typeof(RectTransform), typeof(Image));
            var flashRect = (RectTransform)flashGO.transform;
            flashRect.SetParent(parent, false);
            flashRect.anchorMin = anchorMin;
            flashRect.anchorMax = anchorMax;
            flashRect.offsetMin = new Vector2(1f, 1f);
            flashRect.offsetMax = new Vector2(-1f, -1f);
            var flash = flashGO.GetComponent<Image>();
            flash.raycastTarget = false;
            flash.color = new Color(1f, 0.95f, 1f, 0f);
            readyStates[label] = new ReadyState { Flash = flash, Icon = iconRect, Timer = -1f };

            skillIcons.Add((overlay, null, cooldownRatio, countdown, remainingSeconds, iconImage, label));
        }

        // ---- 스킬 준비 완료 알림 ----
        // 쿨타임이 다 차는 순간 아이콘이 한 번 하얗게 번쩍이며 톡 커졌다 돌아오고, 맑은 "칭" 소리가 난다.
        // 짧은 쿨타임(3초 미만) 스킬은 자주 울려 시끄러우니 번쩍임만, 궁극기(R)는 더 크고 밝은 소리.
        private const float ReadyFlashTime = 0.4f;
        private const float ReadySoundMinCooldown = 3f;

        private class ReadyState
        {
            public Image Flash;
            public RectTransform Icon;
            public float PrevRatio;
            public float CooldownStart = -1f;
            public float Timer;
        }

        private readonly Dictionary<string, ReadyState> readyStates = new();

        private void TickReady(string key, float ratio)
        {
            if (!readyStates.TryGetValue(key, out var st)) return;
            float now = Time.unscaledTime;
            if (st.PrevRatio <= 0f && ratio > 0f) st.CooldownStart = now;
            if (st.PrevRatio > 0f && ratio <= 0f)
            {
                st.Timer = 0f;
                bool longCooldown = st.CooldownStart >= 0f && now - st.CooldownStart >= ReadySoundMinCooldown;
                if (longCooldown) Aethoria.Fx.ProceduralAudio.PlayCue(key == "R" ? Aethoria.Fx.Cue.ReadyBig : Aethoria.Fx.Cue.Ready, key == "R" ? 0.9f : 0.6f);
                st.CooldownStart = -1f;
            }
            st.PrevRatio = ratio;

            if (st.Timer < 0f) return;
            st.Timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(st.Timer / ReadyFlashTime);
            st.Flash.color = new Color(1f, 0.95f, 1f, 0.75f * (1f - t) * (1f - t));
            // 처음 1/3 동안 1.18배까지 커졌다가 돌아온다.
            float punch = t < 0.33f ? Mathf.Sin(t / 0.33f * Mathf.PI * 0.5f) : Mathf.Cos((t - 0.33f) / 0.67f * Mathf.PI * 0.5f);
            float scale = 1f + 0.18f * punch;
            st.Icon.localScale = new Vector3(scale, scale, 1f);
            st.Flash.rectTransform.localScale = st.Icon.localScale;
            if (t >= 1f)
            {
                st.Timer = -1f;
                st.Icon.localScale = Vector3.one;
                st.Flash.rectTransform.localScale = Vector3.one;
                st.Flash.color = new Color(1f, 0.95f, 1f, 0f);
            }
        }

        // 스킬 아이콘 원본(쓰레기통/Resources/Art/UI/SkillIcons에 보관)에서 테두리와 글자 배지를 빼고 안쪽 그림만 잘라 둔 것(Art/UI/SkillSlotArt)을 불러온다.
        // 슬롯 테두리·글자는 HUD 프레임 아트에 그려져 있어서 아이콘의 것과 겹치지 않게 한다.
        private static Sprite LoadSkillIcon(string label)
        {
            return Resources.Load<Sprite>("Art/UI/SkillSlotArt/" + label);
        }

        private static float Ratio(float remaining, float total)
        {
            return total > 0f ? Mathf.Clamp01(remaining / total) : 0f;
        }

        private void Update()
        {
            if (target == null) return;

            float hpRatio = target.MaxHp > 0f ? target.CurrentHp / target.MaxHp : 0f;
            float mpRatio = target.MaxMana > 0f ? target.CurrentMana / target.MaxMana : 0f;
            float expRatio = target.ExpToNextLevel > 0 ? (float)target.CurrentExp / target.ExpToNextLevel : 0f;

            hpFill.fillAmount = Mathf.Clamp01(hpRatio);
            mpFill.fillAmount = Mathf.Clamp01(mpRatio);
            expFill.fillAmount = Mathf.Clamp01(expRatio);

            hpLabel.text = $"{Mathf.CeilToInt(target.CurrentHp)}/{Mathf.CeilToInt(target.MaxHp)}";
            mpLabel.text = $"{Mathf.CeilToInt(target.CurrentMana)}/{Mathf.CeilToInt(target.MaxMana)}";
            levelLabel.text = target.Level.ToString();
            expLabel.text = $"{target.CurrentExp} / {target.ExpToNextLevel}";
            goldLabel.text = target.Gold.ToString("N0");

            foreach (var (overlay, label, cooldownRatio, countdown, remainingSeconds, icon, key) in skillIcons)
            {
                bool locked = skillBook != null && !skillBook.IsLearned(key);
                icon.color = locked ? new Color(0.35f, 0.33f, 0.4f) : Color.white;
                if (locked)
                {
                    overlay.fillAmount = 1f;
                    if (readyStates.TryGetValue(key, out var lockedState)) lockedState.PrevRatio = 0f; // 배우는 순간 번쩍이지 않게
                    if (countdown != null) countdown.text = $"Lv{SkillBook.RequiredLevel(key)}";
                    continue;
                }

                float ratio = cooldownRatio();
                overlay.fillAmount = Mathf.Clamp01(ratio);
                TickReady(key, ratio);
                if (label != null) label.color = ratio > 0f ? new Color(1f, 1f, 1f, 0.5f) : Color.white;

                if (countdown != null)
                {
                    float remaining = remainingSeconds();
                    countdown.text = remaining > 0.05f ? Mathf.CeilToInt(remaining).ToString() : string.Empty;
                }
            }
        }
    }
}
