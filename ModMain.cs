using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using MelonLoader;

[assembly: MelonInfo(typeof(GrannyLegacyKBM.ModMain), "GrannyLegacyKBM", "1.0.0", "CustomMod")]
[assembly: MelonGame(null, null)]

namespace GrannyLegacyKBM
{
    public class ModMain : MelonMod
    {
        private float mouseSensitivity = 2.5f;
        private float masterVolume = 1.0f;
        private bool musicEnabled = true;
        private bool timerEnabled = true;
        private float targetFOV = 105f;

        private bool pauseMenuOpen = false;
        private bool controlsMenuOpen = false;
        private bool reshadeMenuOpen = false;

        private bool hollowBright = true;
        private bool magicBloom = false;
        private bool shotgunGlow = true;
        private bool sharpenEffect = false;

        private Dictionary<string, KeyCode> binds = new Dictionary<string, KeyCode>()
        {
            { "Forward", KeyCode.W },
            { "Backward", KeyCode.S },
            { "Left", KeyCode.A },
            { "Right", KeyCode.D },
            { "Interact", KeyCode.E },
            { "Drop", KeyCode.Space },
            { "Crouch", KeyCode.C },
            { "FastStand", KeyCode.B },
            { "Restart", KeyCode.V }
        };
        private string rebindingAction = null;

        private float speedrunTimer = 0f;
        private float rotX = 0f;
        private float rotY = 0f;
        private bool isCrouching = false;
        private float standHeight = 1.8f;
        private float crouchHeight = 0.9f;
        private bool canInteractNow = false;
        private bool holdingItemNow = false;

        private Button nativeInteractBtn;
        private Button nativeDropBtn;
        private Button nativeCrouchBtn;
        private GUIStyle keyStyle;
        private GUIStyle keyActiveStyle;
        private GUIStyle boxStyle;
        private GUIStyle yellowBtnStyle;

        public override void OnInitializeMelon() { LoadSettings(); }

        private void LoadSettings()
        {
            mouseSensitivity = PlayerPrefs.GetFloat("KBM_Sens", 2.5f);
            masterVolume = PlayerPrefs.GetFloat("KBM_Vol", 1.0f);
            musicEnabled = PlayerPrefs.GetInt("KBM_Music", 1) == 1;
            timerEnabled = PlayerPrefs.GetInt("KBM_Timer", 1) == 1;
            targetFOV = PlayerPrefs.GetFloat("KBM_FOV", 105f);
            foreach (var k in new List<string>(binds.Keys))
            {
                string saved = PlayerPrefs.GetString("KBM_Bind_" + k, binds[k].ToString());
                if (Enum.TryParse(saved, out KeyCode parsed)) binds[k] = parsed;
            }
        }

        private void SaveSettings()
        {
            PlayerPrefs.SetFloat("KBM_Sens", mouseSensitivity);
            PlayerPrefs.SetFloat("KBM_Vol", masterVolume);
            PlayerPrefs.SetInt("KBM_Music", musicEnabled ? 1 : 0);
            PlayerPrefs.SetInt("KBM_Timer", timerEnabled ? 1 : 0);
            PlayerPrefs.SetFloat("KBM_FOV", targetFOV);
            foreach (var kv in binds) PlayerPrefs.SetString("KBM_Bind_" + kv.Key, kv.Value.ToString());
            PlayerPrefs.Save();
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            speedrunTimer = 0f;
            isCrouching = false;
            nativeInteractBtn = null;
            nativeDropBtn = null;
            nativeCrouchBtn = null;
        }
        public override void OnUpdate()
        {
            AudioListener.volume = masterVolume;

            if (!pauseMenuOpen && !reshadeMenuOpen && rebindingAction == null && Input.GetKeyDown(binds["Restart"]))
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (rebindingAction != null) { rebindingAction = null; return; }
                if (controlsMenuOpen) { controlsMenuOpen = false; return; }
                pauseMenuOpen = !pauseMenuOpen;
                if (pauseMenuOpen) reshadeMenuOpen = false;
                Time.timeScale = pauseMenuOpen ? 0f : 1f;
            }

            if (Input.GetKeyDown(KeyCode.Tab) && !pauseMenuOpen)
                reshadeMenuOpen = !reshadeMenuOpen;

            bool inMenuScene = SceneManager.GetActiveScene().name.ToLower().Contains("menu");
            if (inMenuScene || pauseMenuOpen || reshadeMenuOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (timerEnabled && !pauseMenuOpen) speedrunTimer += Time.deltaTime;
            HideTouchUIAndCacheButtons();

            Camera cam = Camera.main;
            CharacterController cc = GameObject.FindObjectOfType<CharacterController>();

            if (cam != null)
            {
                cam.fieldOfView = targetFOV;
                float mx = Input.GetAxis("Mouse X") * mouseSensitivity;
                float my = Input.GetAxis("Mouse Y") * mouseSensitivity;
                rotY += mx;
                rotX = Mathf.Clamp(rotX - my, -85f, 85f);

                if (cc != null)
                {
                    cc.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
                    cam.transform.localRotation = Quaternion.Euler(rotX, 0f, 0f);
                }

                canInteractNow = Physics.SphereCast(cam.transform.position, 0.14f, cam.transform.forward, out _, 2.6f);
                if (nativeInteractBtn != null && nativeInteractBtn.gameObject.activeInHierarchy) canInteractNow = true;
                holdingItemNow = (nativeDropBtn != null && nativeDropBtn.gameObject.activeInHierarchy);

                if (Input.GetKeyDown(binds["Interact"]) && nativeInteractBtn != null) nativeInteractBtn.onClick.Invoke();
                if (Input.GetKeyDown(binds["Drop"]) && nativeDropBtn != null) nativeDropBtn.onClick.Invoke();
            }

            if (cc != null)
            {
                float moveZ = (Input.GetKey(binds["Forward"]) ? 1f : 0f) - (Input.GetKey(binds["Backward"]) ? 1f : 0f);
                float moveX = (Input.GetKey(binds["Right"]) ? 1f : 0f) - (Input.GetKey(binds["Left"]) ? 1f : 0f);
                Vector3 move = (cc.transform.forward * moveZ + cc.transform.right * moveX).normalized;
                cc.SimpleMove(move * (isCrouching ? 2.1f : 4.2f));

                if (Input.GetKeyDown(binds["Crouch"]))
                {
                    isCrouching = !isCrouching;
                    if (nativeCrouchBtn != null) nativeCrouchBtn.onClick.Invoke();
                }

                if (Input.GetKeyDown(binds["FastStand"]) && isCrouching)
                {
                    if (!Physics.SphereCast(cc.transform.position, cc.radius * 0.85f, Vector3.up, out _, standHeight - crouchHeight))
                    {
                        isCrouching = false;
                        cc.height = standHeight;
                        if (nativeCrouchBtn != null) nativeCrouchBtn.onClick.Invoke();
                    }
                }
                cc.height = isCrouching ? Mathf.Lerp(cc.height, crouchHeight, Time.deltaTime * 12f) : standHeight;
            }

            if (hollowBright)
            {
                RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.58f);
                RenderSettings.fogDensity = Mathf.Min(RenderSettings.fogDensity, 0.02f);
            }
            else RenderSettings.ambientLight = new Color(0.18f, 0.18f, 0.20f);
        }

        private void HideTouchUIAndCacheButtons()
        {
            foreach (var btn in GameObject.FindObjectsOfType<Button>(true))
            {
                string n = btn.name.ToLower();
                if (n.Contains("take") || n.Contains("pick") || n.Contains("use") || n.Contains("hand") || n.Contains("interact"))
                { nativeInteractBtn = btn; SetInvisible(btn.gameObject); }
                else if (n.Contains("drop") || n.Contains("throw"))
                { nativeDropBtn = btn; SetInvisible(btn.gameObject); }
                else if (n.Contains("crouch") || n.Contains("sit") || n.Contains("duck"))
                { nativeCrouchBtn = btn; SetInvisible(btn.gameObject); }
            }
            foreach (var img in GameObject.FindObjectsOfType<Image>())
            {
                string n = img.name.ToLower();
                if (n.Contains("joystick") || n.Contains("stick") || n.Contains("touch") || n.Contains("pad"))
                    img.color = new Color(0, 0, 0, 0);
            }
        }

        private void SetInvisible(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
        }

        private void InitStyles()
        {
            if (keyStyle != null) return;
            Texture2D darkTex = MakeTex(2, 2, new Color(0.08f, 0.08f, 0.08f, 0.55f));
            Texture2D activeTex = MakeTex(2, 2, new Color(0.95f, 0.95f, 0.95f, 0.85f));
            Texture2D blackBox = MakeTex(2, 2, new Color(0.03f, 0.03f, 0.03f, 0.94f));

            keyStyle = new GUIStyle(GUI.skin.box) { fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter, fontSize = 13 };
            keyStyle.normal.background = darkTex;
            keyStyle.normal.textColor = Color.white;

            keyActiveStyle = new GUIStyle(keyStyle);
            keyActiveStyle.normal.background = activeTex;
            keyActiveStyle.normal.textColor = Color.black;

            boxStyle = new GUIStyle(GUI.skin.box);
            boxStyle.normal.background = blackBox;
            boxStyle.normal.textColor = Color.white;

            yellowBtnStyle = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = 18 };
            yellowBtnStyle.normal.textColor = Color.yellow;
        }

        private Texture2D MakeTex(int w, int h, Color col)
        {
            Color[] pix = new Color[w * h];
            for (int i = 0; i < pix.Length; i++) pix[i] = col;
            Texture2D res = new Texture2D(w, h);
            res.SetPixels(pix);
            res.Apply();
            return res;
        }

        public override void OnGUI()
        {
            InitStyles();

            if (rebindingAction != null && Event.current != null)
            {
                if (Event.current.isKey && Event.current.type == EventType.KeyDown && Event.current.keyCode != KeyCode.None)
                { binds[rebindingAction] = Event.current.keyCode; rebindingAction = null; SaveSettings(); }
                else if (Event.current.isMouse && Event.current.type == EventType.MouseDown)
                { binds[rebindingAction] = KeyCode.Mouse0 + Event.current.button; rebindingAction = null; SaveSettings(); }
            }

            if (magicBloom)
            {
                GUI.color = new Color(1f, 0.95f, 0.85f, 0.07f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (shotgunGlow && holdingItemNow)
            {
                GUI.color = new Color(1f, 0.75f, 0.3f, 0.09f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            bool inMenu = SceneManager.GetActiveScene().name.ToLower().Contains("menu");

            if (!inMenu && timerEnabled)
            {
                TimeSpan t = TimeSpan.FromSeconds(speedrunTimer);
                GUIStyle ts = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
                ts.normal.textColor = Color.white;
                GUI.Label(new Rect(20, 15, 220, 40), string.Format("{0:D2}:{1:D2}.{2:D2}", t.Minutes, t.Seconds, t.Milliseconds / 10), ts);
            }

            if (!inMenu && !pauseMenuOpen && !reshadeMenuOpen)
            {
                GUIStyle hs = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 18 };
                hs.normal.textColor = Color.white;
                GUI.Label(new Rect(Screen.width / 2f - 10, Screen.height / 2f - 10, 20, 20), "•", hs);

                if (canInteractNow)
                { hs.fontSize = 22; GUI.Label(new Rect(Screen.width / 2f - 30, Screen.height / 2f + 16, 60, 30), "E", hs); }
                if (holdingItemNow)
                { hs.fontSize = 18; GUI.Label(new Rect(Screen.width / 2f - 80, Screen.height - 65, 160, 30), "Space Drop", hs); }
            }

            DrawKeystrokes();
            if (pauseMenuOpen) DrawPauseMenu();
            if (reshadeMenuOpen) DrawReShadeMenu();
        }
        private void DrawKeystrokes()
        {
            float s = 32f, gap = 3f, sx = Screen.width - 310f, sy = Screen.height - 195f;
            KeyBox(sx, sy, s, s, "~", KeyCode.BackQuote);
            KeyBox(sx + (s + gap) * 1, sy, s, s, "1", KeyCode.Alpha1);
            KeyBox(sx + (s + gap) * 2, sy, s, s, "2", KeyCode.Alpha2);
            KeyBox(sx + (s + gap) * 3, sy, s, s, "3", KeyCode.Alpha3);
            KeyBox(sx + (s + gap) * 4, sy, s, s, "4", KeyCode.Alpha4);
            KeyBox(sx + (s + gap) * 5, sy, s, s, "5", KeyCode.Alpha5);

            float r2 = sy + s + gap, x2 = sx + s * 1.4f + gap;
            KeyBox(sx, r2, s * 1.4f, s, "TAB", KeyCode.Tab);
            KeyBox(x2, r2, s, s, "Q", KeyCode.Q);
            KeyBox(x2 + (s + gap) * 1, r2, s, s, "W", KeyCode.W);
            KeyBox(x2 + (s + gap) * 2, r2, s, s, "E", KeyCode.E);
            KeyBox(x2 + (s + gap) * 3, r2, s, s, "R", KeyCode.R);
            KeyBox(x2 + (s + gap) * 4, r2, s, s, "T", KeyCode.T);

            float r3 = r2 + s + gap, x3 = sx + s * 1.7f + gap;
            KeyBox(x3, r3, s, s, "A", KeyCode.A);
            KeyBox(x3 + (s + gap) * 1, r3, s, s, "S", KeyCode.S);
            KeyBox(x3 + (s + gap) * 2, r3, s, s, "D", KeyCode.D);
            KeyBox(x3 + (s + gap) * 3, r3, s, s, "F", KeyCode.F);
            KeyBox(x3 + (s + gap) * 4, r3, s, s, "G", KeyCode.G);

            float r4 = r3 + s + gap, x4 = sx + s * 1.9f + gap;
            KeyBox(sx, r4, s * 1.9f, s, "SHIFT", KeyCode.LeftShift);
            KeyBox(x4, r4, s, s, "Z", KeyCode.Z);
            KeyBox(x4 + (s + gap) * 1, r4, s, s, "X", KeyCode.X);
            KeyBox(x4 + (s + gap) * 2, r4, s, s, "C", KeyCode.C);
            KeyBox(x4 + (s + gap) * 3, r4, s, s, "V", KeyCode.V);
            KeyBox(x4 + (s + gap) * 4, r4, s, s, "B", KeyCode.B);

            float r5 = r4 + s + gap;
            KeyBox(sx, r5, s * 1.5f, s, "CTRL", KeyCode.LeftControl);
            KeyBox(sx + s * 1.5f + gap, r5, s * 1.4f, s, "ALT", KeyCode.LeftAlt);
            KeyBox(sx + s * 2.9f + gap * 2, r5, s * 3.8f, s, "SPACE", KeyCode.Space);

            float mx = sx + 245f, my = sy + 20f;
            KeyBox(mx, my, 24f, 38f, "L", KeyCode.Mouse0);
            KeyBox(mx + 26f, my, 24f, 38f, "R", KeyCode.Mouse1);
            KeyBox(mx, my + 40f, 50f, 55f, "MOUSE", KeyCode.Mouse2);
        }

        private void KeyBox(float x, float y, float w, float h, string lbl, KeyCode c)
        { GUI.Box(new Rect(x, y, w, h), lbl, Input.GetKey(c) ? keyActiveStyle : keyStyle); }

        private void DrawPauseMenu()
        {
            float w = 360f, h = 420f, x = (Screen.width - w) / 2f, y = (Screen.height - h) / 2f;
            GUI.Box(new Rect(x, y, w, h), "", boxStyle);

            if (controlsMenuOpen)
            {
                GUI.Label(new Rect(x + 20, y + 15, w - 40, 30), "CONTROLS (Нажми и выбери клавишу)");
                float cy = y + 55f;
                foreach (var k in new List<string>(binds.Keys))
                {
                    GUI.Label(new Rect(x + 25, cy, 140, 26), k);
                    if (GUI.Button(new Rect(x + 180, cy, 150, 26), rebindingAction == k ? "..." : binds[k].ToString()))
                        rebindingAction = k;
                    cy += 32f;
                }
                if (GUI.Button(new Rect(x + 110, y + h - 45, 140, 32), "Back")) { controlsMenuOpen = false; rebindingAction = null; }
                return;
            }

            GUIStyle ts = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            ts.normal.textColor = Color.white;
            GUI.Label(new Rect(x, y + 15, w, 35), "Options", ts);

            musicEnabled = GUI.Toggle(new Rect(x + 45, y + 65, 110, 28), musicEnabled, " Music");
            timerEnabled = GUI.Toggle(new Rect(x + 195, y + 65, 110, 28), timerEnabled, " Timer");

            GUI.Label(new Rect(x + 45, y + 105, 250, 22), $"Sensitivity: {mouseSensitivity:F2}");
            mouseSensitivity = GUI.HorizontalSlider(new Rect(x + 45, y + 130, w - 90, 20), mouseSensitivity, 0.2f, 10.0f);

            GUI.Label(new Rect(x + 45, y + 160, 250, 22), $"Volume: {(int)(masterVolume * 100)}%");
            masterVolume = GUI.HorizontalSlider(new Rect(x + 45, y + 185, w - 90, 20), masterVolume, 0.0f, 1.0f);

            if (GUI.Button(new Rect(x + 80, y + 225, w - 160, 36), "CONTROLS", yellowBtnStyle)) controlsMenuOpen = true;
            if (GUI.Button(new Rect(x + 90, y + 280, w - 180, 32), "Resume")) { SaveSettings(); pauseMenuOpen = false; Time.timeScale = 1f; }
            if (GUI.Button(new Rect(x + 90, y + 320, w - 180, 32), "Restart Run")) { SaveSettings(); pauseMenuOpen = false; Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
            if (GUI.Button(new Rect(x + 90, y + 360, w - 180, 32), "Quit Game")) { SaveSettings(); pauseMenuOpen = false; Time.timeScale = 1f; SceneManager.LoadScene(0); }
        }

        private void DrawReShadeMenu()
        {
            float w = 340f, h = 290f, x = 25f, y = 70f;
            GUI.Box(new Rect(x, y, w, h), "", boxStyle);
            GUI.Label(new Rect(x + 15, y + 12, w - 30, 26), "ReShade & Visuals [TAB]");

            hollowBright = GUI.Toggle(new Rect(x + 20, y + 48, w - 40, 26), hollowBright, " Hollow Brightness (Светлее)");
            magicBloom = GUI.Toggle(new Rect(x + 20, y + 80, w - 40, 26), magicBloom, " Magic Bloom / Bubble Glow");
            shotgunGlow = GUI.Toggle(new Rect(x + 20, y + 112, w - 40, 26), shotgunGlow, " Shotgun Glow (Дробовик)");
            sharpenEffect = GUI.Toggle(new Rect(x + 20, y + 144, w - 40, 26), sharpenEffect, " Sharpen & Contrast");

            GUI.Label(new Rect(x + 20, y + 182, w - 40, 22), $"Field of View (FOV): {(int)targetFOV}");
            targetFOV = GUI.HorizontalSlider(new Rect(x + 20, y + 208, w - 40, 20), targetFOV, 60f, 105f);

            if (GUI.Button(new Rect(x + 90, y + 242, 160, 30), "Save & Close [TAB]")) { SaveSettings(); reshadeMenuOpen = false; }
        }
    }
}
