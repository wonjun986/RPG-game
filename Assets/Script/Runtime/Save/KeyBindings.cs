using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Aethoria.Save
{
    // 필드 조작 키 배정(설정 > 조작에서 바꾼다). 세이브 슬롯과 상관없이 PlayerPrefs에 한 벌만 저장한다.
    // 메뉴 안의 조작(↑↓←→ 고르기, Z/Enter 확인, X/Esc 닫기)은 바꾸지 않는다 — 키를 잘못 배정해도 메뉴로 되돌릴 수 있게.
    // 다른 동작이 이미 쓰는 키를 고르면 두 동작의 키를 서로 맞바꾼다(같은 키가 두 동작에 걸리지 않게).
    public enum GameAction
    {
        Left, Right, Jump, Down, Attack, Dash,
        SkillQ, SkillW, SkillE, SkillR, SkillA, SkillS, SkillD,
        Potion, Inventory, Status, Map,
    }

    public static class KeyBindings
    {
        private const string PrefPrefix = "keys.";

        public static readonly GameAction[] All = (GameAction[])System.Enum.GetValues(typeof(GameAction));

        private static readonly Dictionary<GameAction, Key> Defaults = new()
        {
            { GameAction.Left, Key.LeftArrow }, { GameAction.Right, Key.RightArrow },
            { GameAction.Jump, Key.UpArrow }, { GameAction.Down, Key.DownArrow },
            { GameAction.Attack, Key.Z }, { GameAction.Dash, Key.LeftShift },
            { GameAction.SkillQ, Key.Q }, { GameAction.SkillW, Key.W }, { GameAction.SkillE, Key.E },
            { GameAction.SkillR, Key.R }, { GameAction.SkillA, Key.A }, { GameAction.SkillS, Key.S },
            { GameAction.SkillD, Key.D }, { GameAction.Potion, Key.F },
            { GameAction.Inventory, Key.I }, { GameAction.Status, Key.C }, { GameAction.Map, Key.M },
        };

        // WASD 이동 묶음: 이동을 WASD로, 그 자리를 쓰던 스킬은 오른손 쪽(J K L U I O P)으로 옮긴다.
        private static readonly Dictionary<GameAction, Key> WasdPreset = new()
        {
            { GameAction.Left, Key.A }, { GameAction.Right, Key.D },
            { GameAction.Jump, Key.W }, { GameAction.Down, Key.S },
            { GameAction.Attack, Key.J }, { GameAction.Dash, Key.Space },
            { GameAction.SkillQ, Key.U }, { GameAction.SkillW, Key.I }, { GameAction.SkillE, Key.O },
            { GameAction.SkillR, Key.P }, { GameAction.SkillA, Key.K }, { GameAction.SkillS, Key.L },
            { GameAction.SkillD, Key.Semicolon }, { GameAction.Potion, Key.F },
            { GameAction.Inventory, Key.Tab }, { GameAction.Status, Key.C }, { GameAction.Map, Key.M },
        };

        // 배정할 수 없는 키: 메뉴 열기/확인/닫기와 시스템 키.
        private static readonly HashSet<Key> Reserved = new()
        {
            Key.Escape, Key.Enter, Key.NumpadEnter, Key.LeftMeta, Key.RightMeta, Key.ContextMenu,
            Key.PrintScreen, Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9, Key.F10, Key.F11, Key.F12,
            Key.Home, Key.End, Key.Insert, Key.Delete, Key.PageUp, Key.PageDown, Key.Backspace,
        };

        private static readonly Dictionary<GameAction, Key> current = new();
        private static bool loaded;

        public static event System.Action Changed;

        public static string ActionName(GameAction action) => action switch
        {
            GameAction.Left => "왼쪽 이동",
            GameAction.Right => "오른쪽 이동",
            GameAction.Jump => "점프",
            GameAction.Down => "아래 (발판 내려가기)",
            GameAction.Attack => "공격 · 대화",
            GameAction.Dash => "대시",
            GameAction.SkillQ => "스킬 · 차원 참격",
            GameAction.SkillW => "스킬 · 악마의 손",
            GameAction.SkillE => "스킬 · 사슬 결계",
            GameAction.SkillR => "궁극기 · 사신 강림",
            GameAction.SkillA => "스킬 · 낫 일섬",
            GameAction.SkillS => "스킬 · 어둠의 주먹",
            GameAction.SkillD => "스킬 · 낫 부메랑",
            GameAction.Potion => "포션 마시기",
            GameAction.Inventory => "장비창",
            GameAction.Status => "스탯창",
            GameAction.Map => "던전 지도",
            _ => action.ToString(),
        };

        public static Key Get(GameAction action)
        {
            EnsureLoaded();
            return current.TryGetValue(action, out var key) ? key : Defaults[action];
        }

        public static bool IsDefault(GameAction action) => Get(action) == Defaults[action];

        public static bool IsReserved(Key key) => key == Key.None || Reserved.Contains(key);

        // 이번 프레임에 눌렀는가. Shift 대시는 기본값일 때 오른쪽 Shift도 받는다.
        public static bool Pressed(GameAction action)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var key = Get(action);
            if (Control(keyboard, key).wasPressedThisFrame) return true;
            return key == Key.LeftShift && keyboard.rightShiftKey.wasPressedThisFrame;
        }

        public static bool Held(GameAction action)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var key = Get(action);
            if (Control(keyboard, key).isPressed) return true;
            return key == Key.LeftShift && keyboard.rightShiftKey.isPressed;
        }

        // 좌우 이동 입력(-1, 0, 1).
        public static float Horizontal()
        {
            float input = 0f;
            if (Held(GameAction.Left)) input -= 1f;
            if (Held(GameAction.Right)) input += 1f;
            return input;
        }

        // 대화·조사(NPC, 분수, 제단 등)는 Z이거나, Z가 아닌 공격 키로도 된다.
        public static bool InteractPressed(Keyboard keyboard)
        {
            if (keyboard == null) return false;
            return keyboard.zKey.wasPressedThisFrame || (Get(GameAction.Attack) != Key.Z && Pressed(GameAction.Attack));
        }

        private static KeyControl Control(Keyboard keyboard, Key key) => keyboard[key];

        // 키를 배정한다. 다른 동작이 그 키를 쓰고 있으면 두 동작의 키를 맞바꾼다.
        public static bool Rebind(GameAction action, Key key)
        {
            if (IsReserved(key)) return false;
            EnsureLoaded();
            var old = Get(action);
            if (old == key) return true;
            foreach (var other in All)
            {
                if (other != action && Get(other) == key) { current[other] = old; Save(other); }
            }
            current[action] = key;
            Save(action);
            Changed?.Invoke();
            return true;
        }

        public static void ResetToDefaults() => ApplyPreset(Defaults);
        public static void ApplyWasdPreset() => ApplyPreset(WasdPreset);

        public static bool MatchesWasdPreset()
        {
            foreach (var pair in WasdPreset) if (Get(pair.Key) != pair.Value) return false;
            return true;
        }

        private static void ApplyPreset(Dictionary<GameAction, Key> preset)
        {
            EnsureLoaded();
            foreach (var action in All)
            {
                current[action] = preset.TryGetValue(action, out var key) ? key : Defaults[action];
                Save(action);
            }
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // 화면에 보일 키 이름("Z", "Shift", "←" …).
        public static string Label(GameAction action) => KeyLabel(Get(action));

        // 안내 문구 속 "{Jump}" "{SkillA}" 같은 자리를 지금 배정된 키 이름으로 바꾼다(키를 바꿔도 안내가 맞게).
        public static string Fill(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            foreach (GameAction action in System.Enum.GetValues(typeof(GameAction)))
                text = text.Replace("{" + action + "}", Label(action));
            return text;
        }

        // 기술서(SkillBook)의 기술 칸 이름("A", "Q" …)에 지금 배정된 키 이름.
        public static string SkillLabel(string skillKey) => skillKey switch
        {
            "Q" => Label(GameAction.SkillQ), "W" => Label(GameAction.SkillW), "E" => Label(GameAction.SkillE),
            "R" => Label(GameAction.SkillR), "A" => Label(GameAction.SkillA), "S" => Label(GameAction.SkillS),
            "D" => Label(GameAction.SkillD), _ => skillKey,
        };

        public static string KeyLabel(Key key) => key switch
        {
            Key.LeftArrow => "←",
            Key.RightArrow => "→",
            Key.UpArrow => "↑",
            Key.DownArrow => "↓",
            Key.LeftShift or Key.RightShift => "Shift",
            Key.LeftCtrl or Key.RightCtrl => "Ctrl",
            Key.LeftAlt or Key.RightAlt => "Alt",
            Key.Space => "Space",
            Key.Tab => "Tab",
            Key.CapsLock => "Caps",
            Key.Semicolon => ";",
            Key.Quote => "'",
            Key.Comma => ",",
            Key.Period => ".",
            Key.Slash => "/",
            Key.Backslash => "\\",
            Key.LeftBracket => "[",
            Key.RightBracket => "]",
            Key.Minus => "-",
            Key.Backquote => "`",
            >= Key.Digit1 and <= Key.Digit9 => ((int)(key - Key.Digit1) + 1).ToString(),
            Key.Digit0 => "0",
            >= Key.Numpad0 and <= Key.Numpad9 => "Num" + (int)(key - Key.Numpad0),
            _ => key.ToString(),
        };

        // 이번 프레임에 눌린 키 하나(키 배정 대기 중에 쓴다). 없으면 Key.None.
        public static Key PressedKeyThisFrame()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return Key.None;
            foreach (var control in keyboard.allKeys)
            {
                if (control != null && control.wasPressedThisFrame) return control.keyCode;
            }
            return Key.None;
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            foreach (var action in All)
            {
                int stored = PlayerPrefs.GetInt(PrefPrefix + action, (int)Defaults[action]);
                var key = System.Enum.IsDefined(typeof(Key), stored) ? (Key)stored : Defaults[action];
                current[action] = IsReserved(key) ? Defaults[action] : key;
            }
        }

        private static void Save(GameAction action) => PlayerPrefs.SetInt(PrefPrefix + action, (int)current[action]);
    }
}
