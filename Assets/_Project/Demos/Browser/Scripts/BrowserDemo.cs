using System;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CardboardXR.Demos.Browser
{
    public class BrowserDemo : Demo
    {
        const int TexWidth = 854;
        const int TexHeight = 480;

        Transform m_WindowRoot;
        GameObject m_DesktopPanel;
        GameObject m_BrowserPanel;
        GameObject m_NotesPanel;
        Text m_NotesBodyText;
        string m_NotesBuffer = "Welcome to CardboardOS 3D Desktop!\nTap Type Note to write, or open YouTube, Chrome, Zomato, Swiggy & WhatsApp Web.";

        RawImage m_ScreenImage;
        Texture2D m_WebTexture;
        Text m_UrlLabel;
        Text m_ClockLabel;
        GameObject m_KeyboardPanel;
        Text m_TypedUrlText;
        string m_TypedBuffer = "https://";
        string m_CurrentUrl = "https://youtube.com";
        float m_WindowScale = 0.78f;
        float m_NextCopyTime;
        bool m_EditingNotes;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject m_Bridge;
        AndroidJavaObject m_Activity;
#endif

        public override void OnDemoEnter(CoreServices core)
        {
            try
            {
                BuildDesktopWindow();
                InitWebView();
                ShowDesktop();
            }
            catch (Exception e)
            {
                Debug.LogError("[BrowserDemo] OnDemoEnter failed: " + e);
            }
        }

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Bridge != null)
            {
                try { m_Bridge.Call("destroy"); } catch { }
                m_Bridge = null;
            }
#endif
        }

        void BuildDesktopWindow()
        {
            if (m_WindowRoot != null)
                return;

            var rootGo = new GameObject("VisionDesktopWindow");
            rootGo.transform.SetParent(transform, false);
            m_WindowRoot = rootGo.transform;
            RecenterWindow();

            var canvasGo = new GameObject("DesktopCanvas");
            canvasGo.transform.SetParent(m_WindowRoot, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<GazeCanvas>();

            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1340f, 860f);
            canvasGo.transform.localScale = Vector3.one * 0.0012f;

            var frameBg = canvasGo.AddComponent<Image>();
            frameBg.color = new Color(0.05f, 0.07f, 0.11f, 0.96f);

            m_DesktopPanel = new GameObject("DesktopWallpaper");
            m_DesktopPanel.transform.SetParent(canvasGo.transform, false);
            var deskRt = m_DesktopPanel.AddComponent<RectTransform>();
            deskRt.anchoredPosition = new Vector2(0f, 34f);
            deskRt.sizeDelta = new Vector2(1316f, 768f);
            var deskImg = m_DesktopPanel.AddComponent<Image>();
            deskImg.color = new Color(0.08f, 0.13f, 0.22f, 0.96f);

            var titleGo = new GameObject("DesktopHeader");
            titleGo.transform.SetParent(m_DesktopPanel.transform, false);
            var titleRt = titleGo.AddComponent<RectTransform>();
            titleRt.anchoredPosition = new Vector2(0f, 315f);
            titleRt.sizeDelta = new Vector2(1200f, 54f);
            var titleTxt = titleGo.AddComponent<Text>();
            titleTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            titleTxt.fontSize = 26;
            titleTxt.alignment = TextAnchor.MiddleLeft;
            titleTxt.color = new Color(0.92f, 0.95f, 1f, 0.95f);
            titleTxt.text = "CardboardOS Desktop   |   Select an App";

            CreateDesktopTile(m_DesktopPanel.transform, "YouTube", "YT", new Color(0.86f, 0.14f, 0.16f, 1f), -460f, 165f, () => OpenWebApp("https://youtube.com"));
            CreateDesktopTile(m_DesktopPanel.transform, "Chrome", "WEB", new Color(0.16f, 0.48f, 0.92f, 1f), -155f, 165f, () => OpenWebApp("https://google.com"));
            CreateDesktopTile(m_DesktopPanel.transform, "Zomato", "ZM", new Color(0.88f, 0.20f, 0.26f, 1f), 155f, 165f, () => OpenWebApp("https://www.zomato.com" + "/fatehabad"));
            CreateDesktopTile(m_DesktopPanel.transform, "Swiggy", "SW", new Color(0.95f, 0.45f, 0.10f, 1f), 460f, 165f, () => OpenWebApp("https://www.swiggy.com" + "/"));
            
            CreateDesktopTile(m_DesktopPanel.transform, "WhatsApp Web", "WA", new Color(0.12f, 0.72f, 0.36f, 1f), -460f, -85f, () => OpenWebApp("https://web.whatsapp.com" + "/"));
            CreateDesktopTile(m_DesktopPanel.transform, "Wikipedia", "WIKI", new Color(0.32f, 0.38f, 0.48f, 1f), -155f, -85f, () => OpenWebApp("https://wikipedia.org"));
            CreateDesktopTile(m_DesktopPanel.transform, "Notes", "NOTE", new Color(0.88f, 0.68f, 0.14f, 1f), 155f, -85f, () => OpenNotesApp());

            m_BrowserPanel = new GameObject("BrowserWindow");
            m_BrowserPanel.transform.SetParent(canvasGo.transform, false);
            var brRt = m_BrowserPanel.AddComponent<RectTransform>();
            brRt.anchoredPosition = new Vector2(0f, 34f);
            brRt.sizeDelta = new Vector2(1316f, 768f);
            var brBg = m_BrowserPanel.AddComponent<Image>();
            brBg.color = new Color(0.08f, 0.09f, 0.12f, 0.98f);

            var screenGo = new GameObject("WebScreen");
            screenGo.transform.SetParent(m_BrowserPanel.transform, false);
            var screenRt = screenGo.AddComponent<RectTransform>();
            screenRt.anchoredPosition = new Vector2(0f, -34f);
            screenRt.sizeDelta = new Vector2(1296f, 686f);
            m_ScreenImage = screenGo.AddComponent<RawImage>();
            
            var trigger = screenGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            entry.callback.AddListener(data => OnScreenPointerClick((PointerEventData)data));
            trigger.triggers.Add(entry);
            CreateButton(m_BrowserPanel.transform, "<", -610f, 346f, 52f, 58f, () => GoBack());
            CreateButton(m_BrowserPanel.transform, ">", -550f, 346f, 52f, 58f, () => GoForward());
            CreateButton(m_BrowserPanel.transform, "Reload", -468f, 346f, 96f, 58f, () => LoadUrl(m_CurrentUrl));
            CreateButton(m_BrowserPanel.transform, "Keys", -364f, 346f, 88f, 58f, () => OpenKeyboard(false));
            CreateButton(m_BrowserPanel.transform, "Mic", -272f, 346f, 76f, 58f, () => StartVoiceSearch());
            CreateButton(m_BrowserPanel.transform, "Up", 330f, 346f, 84f, 58f, () => ScrollWeb(1));
            CreateButton(m_BrowserPanel.transform, "Down", 424f, 346f, 92f, 58f, () => ScrollWeb(-1));
            CreateButton(m_BrowserPanel.transform, "Minimize", 554f, 346f, 138f, 58f, () => ShowDesktop(), new Color(0.18f, 0.42f, 0.82f, 1f));

            var urlGo = new GameObject("UrlText");
            urlGo.transform.SetParent(m_BrowserPanel.transform, false);
            var urlRt = urlGo.AddComponent<RectTransform>();
            urlRt.anchoredPosition = new Vector2(20f, 346f);
            urlRt.sizeDelta = new Vector2(460f, 54f);
            m_UrlLabel = urlGo.AddComponent<Text>();
            m_UrlLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_UrlLabel.fontSize = 18;
            m_UrlLabel.alignment = TextAnchor.MiddleLeft;
            m_UrlLabel.color = new Color(0.85f, 0.90f, 1f, 1f);
            m_UrlLabel.text = "youtube.com";

            var urlTrigger = urlGo.AddComponent<EventTrigger>();
            var urlClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            urlClick.callback.AddListener(_ => OpenKeyboard(false));
            urlTrigger.triggers.Add(urlClick);

            m_NotesPanel = new GameObject("NotesWindow");
            m_NotesPanel.transform.SetParent(canvasGo.transform, false);
            var nRt = m_NotesPanel.AddComponent<RectTransform>();
            nRt.anchoredPosition = new Vector2(0f, 34f);
            nRt.sizeDelta = new Vector2(1060f, 640f);
            var nBg = m_NotesPanel.AddComponent<Image>();
            nBg.color = new Color(0.11f, 0.12f, 0.16f, 0.98f);

            var nBodyGo = new GameObject("NotesBody");
            nBodyGo.transform.SetParent(m_NotesPanel.transform, false);
            var nbRt = nBodyGo.AddComponent<RectTransform>();
            nbRt.anchoredPosition = new Vector2(0f, -20f);
            nbRt.sizeDelta = new Vector2(980f, 480f);
            m_NotesBodyText = nBodyGo.AddComponent<Text>();
            m_NotesBodyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_NotesBodyText.fontSize = 24;
            m_NotesBodyText.alignment = TextAnchor.UpperLeft;
            m_NotesBodyText.color = Color.white;
            m_NotesBodyText.text = m_NotesBuffer;

            CreateButton(m_NotesPanel.transform, "Type Note", -360f, 272f, 170f, 58f, () => OpenKeyboard(true), new Color(0.18f, 0.45f, 0.85f, 1f));
            CreateButton(m_NotesPanel.transform, "Clear", -185f, 272f, 130f, 58f, () => { m_NotesBuffer = ""; m_NotesBodyText.text = ""; });
            CreateButton(m_NotesPanel.transform, "Close", 420f, 272f, 130f, 58f, () => ShowDesktop(), new Color(0.75f, 0.20f, 0.24f, 1f));

            var taskbarGo = new GameObject("WindowsTaskbar");
            taskbarGo.transform.SetParent(canvasGo.transform, false);
            var tbRt = taskbarGo.AddComponent<RectTransform>();
            tbRt.anchoredPosition = new Vector2(0f, -390f);
            tbRt.sizeDelta = new Vector2(1316f, 68f);
            var tbBg = taskbarGo.AddComponent<Image>();
            tbBg.color = new Color(0.04f, 0.05f, 0.08f, 0.98f);

            CreateButton(taskbarGo.transform, "Desktop", -575f, 0f, 136f, 54f, () => ShowDesktop(), new Color(0.16f, 0.48f, 0.92f, 1f));
            CreateButton(taskbarGo.transform, "YouTube", -432f, 0f, 124f, 54f, () => OpenWebApp("https://youtube.com"));
            CreateButton(taskbarGo.transform, "Chrome", -298f, 0f, 120f, 54f, () => OpenWebApp("https://google.com"));
            CreateButton(taskbarGo.transform, "Zomato", -168f, 0f, 118f, 54f, () => OpenWebApp("https://www.zomato.com" + "/fatehabad"));
            CreateButton(taskbarGo.transform, "Swiggy", -40f, 0f, 118f, 54f, () => OpenWebApp("https://www.swiggy.com" + "/"));
            CreateButton(taskbarGo.transform, "WhatsApp", 96f, 0f, 134f, 54f, () => OpenWebApp("https://web.whatsapp.com" + "/"));

            CreateButton(taskbarGo.transform, "-", 250f, 0f, 54f, 54f, () => ResizeWindow(-0.18f));
            CreateButton(taskbarGo.transform, "+", 312f, 0f, 54f, 54f, () => ResizeWindow(0.18f));
            CreateButton(taskbarGo.transform, "Center", 412f, 0f, 118f, 54f, () => RecenterWindow());

            var clockGo = new GameObject("TaskbarClock");
            clockGo.transform.SetParent(taskbarGo.transform, false);
            var clkRt = clockGo.AddComponent<RectTransform>();
            clkRt.anchoredPosition = new Vector2(565f, 0f);
            clkRt.sizeDelta = new Vector2(150f, 54f);
            m_ClockLabel = clockGo.AddComponent<Text>();
            m_ClockLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_ClockLabel.fontSize = 20;
            m_ClockLabel.alignment = TextAnchor.MiddleRight;
            m_ClockLabel.color = new Color(0.88f, 0.92f, 1f, 1f);
            m_ClockLabel.text = DateTime.Now.ToString("hh:mm tt");

            BuildVrKeyboard(canvasGo.transform);

            var grabGo = new GameObject("VisionGrabBar");
            grabGo.transform.SetParent(m_WindowRoot, false);
            grabGo.transform.localPosition = new Vector3(0f, -0.59f, 0f);
            var grabCanvas = grabGo.AddComponent<Canvas>();
            grabCanvas.renderMode = RenderMode.WorldSpace;
            var grabRt = grabGo.GetComponent<RectTransform>();
            grabRt.sizeDelta = new Vector2(440f, 36f);
            grabGo.transform.localScale = Vector3.one * 0.0012f;
            var pillImg = grabGo.AddComponent<Image>();
            pillImg.color = new Color(0.92f, 0.94f, 0.98f, 1f);

            var grabCol = grabGo.AddComponent<BoxCollider>();
            grabCol.size = new Vector3(440f, 36f, 30f);

            var rb = rootGo.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
            var grab = rootGo.AddComponent<XRGrabInteractable>();
            grab.colliders.Add(grabCol);
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.useDynamicAttach = true;
            grab.smoothPosition = true;
            grab.smoothPositionAmount = 12f;
            grab.trackRotation = false;
            grab.throwOnDetach = false;

            m_WindowRoot.localScale = Vector3.one * m_WindowScale;
        }
        void CreateDesktopTile(Transform parent, string appName, string badge, Color badgeColor, float x, float y, Action onClick)
        {
            var tileGo = new GameObject(appName + "Tile");
            tileGo.transform.SetParent(parent, false);
            var rt = tileGo.AddComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(240f, 195f);

            var bg = tileGo.AddComponent<Image>();
            bg.color = new Color(0.13f, 0.18f, 0.28f, 0.92f);

            var trigger = tileGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            entry.callback.AddListener(_ => onClick?.Invoke());
            trigger.triggers.Add(entry);

            var iconGo = new GameObject("IconBadge");
            iconGo.transform.SetParent(tileGo.transform, false);
            var iRt = iconGo.AddComponent<RectTransform>();
            iRt.anchoredPosition = new Vector2(0f, 24f);
            iRt.sizeDelta = new Vector2(96f, 96f);
            var iImg = iconGo.AddComponent<Image>();
            iImg.color = badgeColor;

            var bTxtGo = new GameObject("BadgeText");
            bTxtGo.transform.SetParent(iconGo.transform, false);
            var btRt = bTxtGo.AddComponent<RectTransform>();
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.offsetMin = Vector2.zero;
            btRt.offsetMax = Vector2.zero;
            var bTxt = bTxtGo.AddComponent<Text>();
            bTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bTxt.fontSize = 26;
            bTxt.fontStyle = FontStyle.Bold;
            bTxt.alignment = TextAnchor.MiddleCenter;
            bTxt.color = Color.white;
            bTxt.text = badge;

            var lblGo = new GameObject("AppLabel");
            lblGo.transform.SetParent(tileGo.transform, false);
            var lRt = lblGo.AddComponent<RectTransform>();
            lRt.anchoredPosition = new Vector2(0f, -56f);
            lRt.sizeDelta = new Vector2(224f, 44f);
            var lbl = lblGo.AddComponent<Text>();
            lbl.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lbl.fontSize = 21;
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = Color.white;
            lbl.text = appName;
        }

        void ShowDesktop()
        {
            if (m_DesktopPanel != null) m_DesktopPanel.SetActive(true);
            if (m_BrowserPanel != null) m_BrowserPanel.SetActive(false);
            if (m_NotesPanel != null) m_NotesPanel.SetActive(false);
            if (m_KeyboardPanel != null) m_KeyboardPanel.SetActive(false);
        }

        void OpenWebApp(string url)
        {
            if (m_DesktopPanel != null) m_DesktopPanel.SetActive(false);
            if (m_NotesPanel != null) m_NotesPanel.SetActive(false);
            if (m_BrowserPanel != null) m_BrowserPanel.SetActive(true);
            LoadUrl(url);
        }

        void OpenNotesApp()
        {
            if (m_DesktopPanel != null) m_DesktopPanel.SetActive(false);
            if (m_BrowserPanel != null) m_BrowserPanel.SetActive(false);
            if (m_NotesPanel != null) m_NotesPanel.SetActive(true);
        }

        void ResizeWindow(float delta)
        {
            if (m_WindowRoot == null)
                return;
            m_WindowScale = Mathf.Clamp(m_WindowScale + delta, 0.5f, 2.2f);
            m_WindowRoot.localScale = Vector3.one * m_WindowScale;
        }

        void BuildVrKeyboard(Transform parent)
        {
            m_KeyboardPanel = new GameObject("VrKeyboardPanel");
            m_KeyboardPanel.transform.SetParent(parent, false);
            var kbRt = m_KeyboardPanel.AddComponent<RectTransform>();
            kbRt.anchoredPosition = new Vector2(0f, -135f);
            kbRt.sizeDelta = new Vector2(1060f, 390f);
            m_KeyboardPanel.transform.localPosition = new Vector3(0f, -135f, -25f);

            var kbBg = m_KeyboardPanel.AddComponent<Image>();
            kbBg.color = new Color(0.06f, 0.07f, 0.10f, 0.98f);

            var inputBg = new GameObject("TypedUrlBar");
            inputBg.transform.SetParent(m_KeyboardPanel.transform, false);
            var inRt = inputBg.AddComponent<RectTransform>();
            inRt.anchoredPosition = new Vector2(-115f, 150f);
            inRt.sizeDelta = new Vector2(760f, 54f);
            var inImg = inputBg.AddComponent<Image>();
            inImg.color = new Color(0.15f, 0.17f, 0.22f, 1f);

            var txtGo = new GameObject("TypedText");
            txtGo.transform.SetParent(inputBg.transform, false);
            var tRt = txtGo.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(16f, 0f);
            tRt.offsetMax = new Vector2(-16f, 0f);
            m_TypedUrlText = txtGo.AddComponent<Text>();
            m_TypedUrlText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_TypedUrlText.fontSize = 24;
            m_TypedUrlText.alignment = TextAnchor.MiddleLeft;
            m_TypedUrlText.color = Color.white;
            m_TypedUrlText.text = m_TypedBuffer;

            CreateButton(m_KeyboardPanel.transform, "OK", 345f, 150f, 110f, 54f, () => SubmitVrKeyboard());
            CreateButton(m_KeyboardPanel.transform, "X", 455f, 150f, 75f, 54f, () => m_KeyboardPanel.SetActive(false));

            string[] rows = new[]
            {
                "1234567890",
                "qwertyuiop",
                "asdfghjkl-",
                "zxcvbnm./:"
            };

            for (int r = 0; r < rows.Length; r++)
            {
                string row = rows[r];
                float y = 82f - r * 64f;
                float startX = -((row.Length - 1) * 92f) * 0.5f;
                for (int c = 0; c < row.Length; c++)
                {
                    string ch = row[c].ToString();
                    CreateButton(m_KeyboardPanel.transform, ch, startX + c * 92f, y, 82f, 54f, () => AppendKey(ch));
                }
            }

            CreateButton(m_KeyboardPanel.transform, "Space", -320f, -168f, 130f, 52f, () => AppendKey(" "));
            CreateButton(m_KeyboardPanel.transform, ".com", -175f, -168f, 125f, 52f, () => AppendKey(".com"));
            CreateButton(m_KeyboardPanel.transform, "Clear", -35f, -168f, 125f, 52f, () => SetBuffer(""));
            CreateButton(m_KeyboardPanel.transform, "Del", 105f, -168f, 125f, 52f, () => BackspaceKey());
            CreateButton(m_KeyboardPanel.transform, "Done", 265f, -168f, 155f, 52f, () => SubmitVrKeyboard());

            m_KeyboardPanel.SetActive(false);
        }

        void OpenKeyboard(bool forNotes)
        {
            if (m_KeyboardPanel == null)
                return;
            m_EditingNotes = forNotes;
            m_KeyboardPanel.SetActive(true);
            SetBuffer(forNotes ? m_NotesBuffer : m_CurrentUrl);
        }
        void AppendKey(string s)
        {
            m_TypedBuffer += s;
            if (m_TypedUrlText != null)
                m_TypedUrlText.text = m_TypedBuffer;
        }

        void SetBuffer(string s)
        {
            m_TypedBuffer = s;
            if (m_TypedUrlText != null)
                m_TypedUrlText.text = m_TypedBuffer;
        }

        void BackspaceKey()
        {
            if (m_TypedBuffer.Length > 0)
            {
                m_TypedBuffer = m_TypedBuffer.Substring(0, m_TypedBuffer.Length - 1);
                if (m_TypedUrlText != null)
                    m_TypedUrlText.text = m_TypedBuffer;
            }
        }

        void SubmitVrKeyboard()
        {
            if (m_EditingNotes)
            {
                m_NotesBuffer = m_TypedBuffer;
                if (m_NotesBodyText != null)
                    m_NotesBodyText.text = m_NotesBuffer;
            }
            else
            {
                string url = m_TypedBuffer.Trim();
                if (!string.IsNullOrEmpty(url))
                {
                    if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                        url = "https://" + url;
                    LoadUrl(url);
                }
            }
            if (m_KeyboardPanel != null)
                m_KeyboardPanel.SetActive(false);
        }

        void StartVoiceSearch()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            _ = Microphone.devices;
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                Permission.RequestUserPermission(Permission.Microphone);
                if (m_UrlLabel != null)
                    m_UrlLabel.text = "Allow Mic & tap";
                return;
            }
            if (m_Activity == null)
                return;

            if (m_UrlLabel != null)
                m_UrlLabel.text = "Listening...";

            m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    using (var srClass = new AndroidJavaClass("android.speech.SpeechRecognizer"))
                    {
                        if (!srClass.CallStatic<bool>("isRecognitionAvailable", m_Activity))
                        {
                            if (m_UrlLabel != null)
                                m_UrlLabel.text = "No voice svc";
                            return;
                        }
                        var recognizer = srClass.CallStatic<AndroidJavaObject>("createSpeechRecognizer", m_Activity);
                        var intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH");
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form");
                        intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.MAX_RESULTS", 1);
                        recognizer.Call("setRecognitionListener", new VoiceListenerProxy(this, recognizer));
                        recognizer.Call("startListening", intent);
                    }
                }
                catch (Exception e)
                {
                    if (m_UrlLabel != null)
                        m_UrlLabel.text = "Mic: " + e.GetType().Name;
                }
            }));
#endif
        }

        void RecenterWindow()
        {
            if (m_WindowRoot == null)
                return;

            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                if (flatForward.sqrMagnitude < 0.01f)
                    flatForward = Vector3.forward;
                m_WindowRoot.position = cam.transform.position + flatForward * 1.25f;
                m_WindowRoot.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
            }
            else
            {
                m_WindowRoot.position = new Vector3(0f, 1.35f, 1.25f);
            }
        }

        void CreateButton(Transform parent, string label, float xPos, float yPos, float width, float height, Action onClick, Color? bgColor = null)
        {
            var btnGo = new GameObject(label + "Btn");
            btnGo.transform.SetParent(parent, false);
            var rt = btnGo.AddComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(xPos, yPos);
            rt.sizeDelta = new Vector2(width, height);

            var img = btnGo.AddComponent<Image>();
            img.color = bgColor ?? new Color(0.22f, 0.26f, 0.35f, 1f);

            var trigger = btnGo.AddComponent<EventTrigger>();
            var clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            clickEntry.callback.AddListener(_ => onClick?.Invoke());
            trigger.triggers.Add(clickEntry);

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(btnGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var txt = txtGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 19;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;
        }
        
        void OnScreenPointerClick(PointerEventData eventData)
        {
            if (m_ScreenImage == null)
                return;

            var rt = m_ScreenImage.rectTransform;
            Vector2 local;
            if (eventData.pointerCurrentRaycast.isValid)
            {
                Vector3 local3 = rt.InverseTransformPoint(eventData.pointerCurrentRaycast.worldPosition);
                local = new Vector2(local3.x, local3.y);
            }
            else if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rt, eventData.position, eventData.pressEventCamera, out local))
            {
                return;
            }

            float nx = Mathf.Clamp01((local.x - rt.rect.x) / rt.rect.width);
            float ny = Mathf.Clamp01(1f - ((local.y - rt.rect.y) / rt.rect.height));
#if UNITY_ANDROID && !UNITY_EDITOR
            m_Bridge?.Call("sendClick", nx, ny);
#endif
        }

        void Update()
        {
            if (m_ClockLabel != null && Time.frameCount % 60 == 0)
                m_ClockLabel.text = DateTime.Now.ToString("hh:mm tt");

#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Bridge != null && m_BrowserPanel != null && m_BrowserPanel.activeSelf)
            {
                if (m_Bridge.Call<bool>("hasNewFrame"))
                {
                    byte[] raw = m_Bridge.Call<byte[]>("consumeFrame");
                    if (raw != null && raw.Length == TexWidth * TexHeight * 4)
                    {
                        m_WebTexture.LoadRawTextureData(raw);
                        m_WebTexture.Apply(false);
                    }
                }
                if (Time.unscaledTime >= m_NextCopyTime)
                {
                    m_NextCopyTime = Time.unscaledTime + 0.066f;
                    m_Bridge.Call("requestFrame");
                }
                string latest = m_Bridge.Call<string>("getCurrentUrl");
                if (!string.IsNullOrEmpty(latest) && latest != m_CurrentUrl && m_UrlLabel != null)
                {
                    m_CurrentUrl = latest;
                    m_UrlLabel.text = m_CurrentUrl.Replace("https://", "").Replace("www.", "");
                }
            }
#endif
        }

        void InitWebView()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            m_WebTexture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false);
            m_ScreenImage.material = null;
            m_ScreenImage.texture = m_WebTexture;
            m_ScreenImage.uvRect = new Rect(0f, 1f, 1f, -1f);

            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                m_Activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                m_Bridge = new AndroidJavaObject(
                    "com.cardboardxr.browser.WebSurfaceBridge",
                    m_Activity,
                    TexWidth,
                    TexHeight,
                    m_CurrentUrl
                );
            }
#endif
        }

        void LoadUrl(string url)
        {
            m_CurrentUrl = url;
            if (m_UrlLabel != null)
                m_UrlLabel.text = url.Replace("https://", "").Replace("www.", "");

#if UNITY_ANDROID && !UNITY_EDITOR
            m_Bridge?.Call("loadUrl", url);
#endif
        }

        void GoBack()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            m_Bridge?.Call("goBack");
#endif
        }

        void GoForward()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            m_Bridge?.Call("goForward");
#endif
        }

        void ScrollWeb(int direction)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            m_Bridge?.Call("scrollBy", 0, -direction * 220);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        class VoiceListenerProxy : AndroidJavaProxy
        {
            readonly BrowserDemo m_Owner;
            readonly AndroidJavaObject m_Recognizer;

            public VoiceListenerProxy(BrowserDemo owner, AndroidJavaObject recognizer)
                : base("android.speech.RecognitionListener")
            {
                m_Owner = owner;
                m_Recognizer = recognizer;
            }

            public void onReadyForSpeech(AndroidJavaObject p) { }
            public void onBeginningOfSpeech() { }
            public void onRmsChanged(float v) { }
            public void onBufferReceived(byte[] b) { }
            public void onEndOfSpeech() { }
            public void onPartialResults(AndroidJavaObject b) { }
            public void onEvent(int t, AndroidJavaObject p) { }

            public void onError(int error)
            {
                if (m_Owner != null && m_Owner.m_UrlLabel != null)
                    m_Owner.m_UrlLabel.text = "Voice err: " + error;
                try { m_Recognizer?.Call("destroy"); } catch { }
            }

            public void onResults(AndroidJavaObject results)
            {
                try
                {
                    var list = results.Call<AndroidJavaObject>("getStringArrayList", "results_recognition");
                    if (list != null && list.Call<int>("size") > 0)
                    {
                        string query = list.Call<string>("get", 0);
                        string encoded = Uri.EscapeDataString(query);
                        string googleBase = "https://google.com" + "/search?q=";
                        string ytBase = "https://youtube.com" + "/results?search_query=";
                        string searchUrl = m_Owner.m_CurrentUrl.Contains("google.")
                            ? googleBase + encoded
                            : ytBase + encoded;
                        m_Owner.LoadUrl(searchUrl);
                    }
                }
                catch { }
                try { m_Recognizer?.Call("destroy"); } catch { }
            }
        }
#endif
    }
}
