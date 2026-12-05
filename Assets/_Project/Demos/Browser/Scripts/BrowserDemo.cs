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
        const int TexWidth = 960;
        const int TexHeight = 540;

        Transform m_WindowRoot;
        RawImage m_ScreenImage;
        Texture2D m_WebTexture;
        Text m_UrlLabel;
        GameObject m_KeyboardPanel;
        Text m_TypedUrlText;
        string m_TypedBuffer = "https://";
        string m_CurrentUrl = "https://youtube.com";
        float m_WindowScale = 0.75f;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject m_WebView;
        AndroidJavaObject m_Dialog;
        AndroidJavaObject m_Activity;
        AndroidJavaObject m_Bitmap;
        AndroidJavaObject m_Handler;
        AndroidJavaProxy m_CopyListener;
        byte[] m_PixelBuffer;
        bool m_FrameReady;
        bool m_CopyInFlight;
        float m_NextCaptureTime;
#endif

        public override void OnDemoEnter(CoreServices core)
        {
            try
            {
                BuildVisionProWindow();
                InitWebView(m_CurrentUrl);
            }
            catch (Exception e)
            {
                Debug.LogError("[BrowserDemo] OnDemoEnter failed: " + e);
            }
        }

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
            {
                var wv = m_WebView;
                var dlg = m_Dialog;
                m_WebView = null;
                m_Dialog = null;
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        if (dlg != null)
                            dlg.Call("dismiss");
                        wv.Call("destroy");
                    }
                    catch { }
                }));
            }
#endif
        }

        void BuildVisionProWindow()
        {
            if (m_WindowRoot != null)
                return;

            var rootGo = new GameObject("VisionBrowserWindow");
            rootGo.transform.SetParent(transform, false);
            m_WindowRoot = rootGo.transform;
            RecenterWindow();

            var canvasGo = new GameObject("BrowserCanvas");
            canvasGo.transform.SetParent(m_WindowRoot, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<GazeCanvas>();

            var rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1320f, 900f);
            canvasGo.transform.localScale = Vector3.one * 0.0012f;

            var bg = canvasGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.12f, 0.96f);

            var screenGo = new GameObject("WebScreen");
            screenGo.transform.SetParent(canvasGo.transform, false);
            var screenRt = screenGo.AddComponent<RectTransform>();
            screenRt.anchoredPosition = new Vector2(0f, -45f);
            screenRt.sizeDelta = new Vector2(1280f, 720f);

            m_WebTexture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false);
            m_ScreenImage = screenGo.AddComponent<RawImage>();
            m_ScreenImage.texture = m_WebTexture;
            m_ScreenImage.color = Color.white;
            m_ScreenImage.uvRect = new Rect(0f, 1f, 1f, -1f);

            var trigger = screenGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(data => OnScreenPointerClick((PointerEventData)data));
            trigger.triggers.Add(entry);

            CreateButton(canvasGo.transform, "<", -615f, 392f, 48f, 84f, () => GoBack());
            CreateButton(canvasGo.transform, ">", -560f, 392f, 48f, 84f, () => GoForward());
            CreateButton(canvasGo.transform, "Reload", -482f, 392f, 92f, 84f, () => LoadUrl(m_CurrentUrl));
            CreateButton(canvasGo.transform, "YouTube", -372f, 392f, 108f, 84f, () => LoadUrl("https://youtube.com"));
            CreateButton(canvasGo.transform, "Google", -258f, 392f, 100f, 84f, () => LoadUrl("https://google.com"));
            CreateButton(canvasGo.transform, "Keys", -162f, 392f, 80f, 84f, () => ToggleVrKeyboard());
            CreateButton(canvasGo.transform, "Mic", -80f, 392f, 68f, 84f, () => StartVoiceSearch());
            CreateButton(canvasGo.transform, "-", 185f, 392f, 48f, 84f, () => ResizeWindow(-0.2f));
            CreateButton(canvasGo.transform, "+", 240f, 392f, 48f, 84f, () => ResizeWindow(0.2f));
            CreateButton(canvasGo.transform, "Center", 328f, 392f, 98f, 84f, () => RecenterWindow());
            CreateButton(canvasGo.transform, "Up", 435f, 392f, 88f, 84f, () => ScrollWeb(1));
            CreateButton(canvasGo.transform, "Down", 542f, 392f, 98f, 84f, () => ScrollWeb(-1));

            var urlGo = new GameObject("UrlText");
            urlGo.transform.SetParent(canvasGo.transform, false);
            var urlRt = urlGo.AddComponent<RectTransform>();
            urlRt.anchoredPosition = new Vector2(80f, 392f);
            urlRt.sizeDelta = new Vector2(145f, 80f);
            m_UrlLabel = urlGo.AddComponent<Text>();
            m_UrlLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_UrlLabel.fontSize = 15;
            m_UrlLabel.alignment = TextAnchor.MiddleLeft;
            m_UrlLabel.color = new Color(0.8f, 0.85f, 0.95f, 1f);
            m_UrlLabel.text = "youtube.com";

            var urlTrigger = urlGo.AddComponent<EventTrigger>();
            var urlClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            urlClick.callback.AddListener(_ => ToggleVrKeyboard());
            urlTrigger.triggers.Add(urlClick);

            BuildVrKeyboard(canvasGo.transform);

            var grabGo = new GameObject("VisionGrabBar");
            grabGo.transform.SetParent(m_WindowRoot, false);
            grabGo.transform.localPosition = new Vector3(0f, -0.58f, 0f);
            var grabCanvas = grabGo.AddComponent<Canvas>();
            grabCanvas.renderMode = RenderMode.WorldSpace;
            var grabRt = grabGo.GetComponent<RectTransform>();
            grabRt.sizeDelta = new Vector2(420f, 36f);
            grabGo.transform.localScale = Vector3.one * 0.0012f;
            var pillImg = grabGo.AddComponent<Image>();
            pillImg.color = new Color(0.92f, 0.94f, 0.98f, 1f);

            var grabCol = grabGo.AddComponent<BoxCollider>();
            grabCol.size = new Vector3(420f, 36f, 30f);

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

        void ResizeWindow(float delta)
        {
            if (m_WindowRoot == null)
                return;
            m_WindowScale = Mathf.Clamp(m_WindowScale + delta, 0.5f, 2.2f);
            m_WindowRoot.localScale = Vector3.one * m_WindowScale;
        }

        void TogglePassthroughAspect()
        {
            PassthroughController.FillLensView = !PassthroughController.FillLensView;
            if (m_UrlLabel != null)
                m_UrlLabel.text = PassthroughController.FillLensView ? "View: 1:1" : "View: 16:9";
        }
        void BuildVrKeyboard(Transform parent)
        {
            m_KeyboardPanel = new GameObject("VrKeyboardPanel");
            m_KeyboardPanel.transform.SetParent(parent, false);
            var kbRt = m_KeyboardPanel.AddComponent<RectTransform>();
            kbRt.anchoredPosition = new Vector2(0f, -150f);
            kbRt.sizeDelta = new Vector2(1060f, 390f);
            m_KeyboardPanel.transform.localPosition = new Vector3(0f, -150f, -25f);

            var kbBg = m_KeyboardPanel.AddComponent<Image>();
            kbBg.color = new Color(0.06f, 0.07f, 0.10f, 0.97f);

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

            CreateButton(m_KeyboardPanel.transform, "GO", 345f, 150f, 110f, 54f, () => SubmitVrKeyboard());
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

            CreateButton(m_KeyboardPanel.transform, ".com", -320f, -168f, 130f, 52f, () => AppendKey(".com"));
            CreateButton(m_KeyboardPanel.transform, "youtube.com", -145f, -168f, 195f, 52f, () => SetBuffer("https://youtube.com"));
            CreateButton(m_KeyboardPanel.transform, "Clear", 45f, -168f, 130f, 52f, () => SetBuffer("https://"));
            CreateButton(m_KeyboardPanel.transform, "Del", 200f, -168f, 130f, 52f, () => BackspaceKey());
            CreateButton(m_KeyboardPanel.transform, "Load", 355f, -168f, 140f, 52f, () => SubmitVrKeyboard());

            m_KeyboardPanel.SetActive(false);
        }

        void ToggleVrKeyboard()
        {
            if (m_KeyboardPanel == null)
                return;
            bool next = !m_KeyboardPanel.activeSelf;
            m_KeyboardPanel.SetActive(next);
            if (next)
                SetBuffer(m_CurrentUrl);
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
            string url = m_TypedBuffer.Trim();
            if (!string.IsNullOrEmpty(url))
            {
                if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                    url = "https://" + url;
                LoadUrl(url);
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
                        bool available = srClass.CallStatic<bool>("isRecognitionAvailable", m_Activity);
                        if (!available)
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
        void CreateButton(Transform parent, string label, float xPos, float yPos, float width, float height, Action onClick)
        {
            var btnGo = new GameObject(label + "Btn");
            btnGo.transform.SetParent(parent, false);
            var rt = btnGo.AddComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(xPos, yPos);
            rt.sizeDelta = new Vector2(width, height);

            var img = btnGo.AddComponent<Image>();
            img.color = new Color(0.24f, 0.28f, 0.36f, 1f);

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
            txt.fontSize = 20;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;
        }

        void OnScreenPointerClick(PointerEventData data)
        {
            if (m_ScreenImage == null)
                return;

            var rt = m_ScreenImage.rectTransform;
            Vector3 worldHit = data.pointerCurrentRaycast.worldPosition;
            Vector2 localPt = rt.InverseTransformPoint(worldHit);
            Rect r = rt.rect;
            float u = Mathf.Clamp01((localPt.x - r.x) / r.width);
            float v = Mathf.Clamp01(1f - ((localPt.y - r.y) / r.height));
            int px = Mathf.RoundToInt(u * TexWidth);
            int py = Mathf.RoundToInt(v * TexHeight);
            SendTouchClick(px, py);
        }

        void Update()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_FrameReady && m_PixelBuffer != null && m_WebTexture != null)
            {
                m_FrameReady = false;
                m_WebTexture.LoadRawTextureData(m_PixelBuffer);
                m_WebTexture.Apply(false);
            }

            if (m_WebView != null && !m_CopyInFlight && Time.unscaledTime >= m_NextCaptureTime)
            {
                m_NextCaptureTime = Time.unscaledTime + (1f / 20f);
                m_Activity?.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        m_WebView.Call("evaluateJavascript",
                            "(function(){var v=document.querySelector('video');if(!v||v.paused)return;var c=document.getElementById('__vr_vid');if(!c){c=document.createElement('canvas');c.id='__vr_vid';c.style.cssText='position:absolute;inset:0;width:100%;height:100%;pointer-events:none;z-index:9999;';v.parentElement&&v.parentElement.appendChild(c);}c.width=v.videoWidth||640;c.height=v.videoHeight||360;c.getContext('2d').drawImage(v,0,0,c.width,c.height);})();",
                            null);
                    }
                    catch { }
                }));
                CaptureWebViewPixelCopy();
            }
#endif
        }

        void InitWebView(string url)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    m_Activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                }

                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        var looperClass = new AndroidJavaClass("android.os.Looper");
                        var mainLooper = looperClass.CallStatic<AndroidJavaObject>("getMainLooper");
                        m_Handler = new AndroidJavaObject("android.os.Handler", mainLooper);
                        m_CopyListener = new PixelCopyListenerProxy(this);

                        m_WebView = new AndroidJavaObject("android.webkit.WebView", m_Activity);
                        m_WebView.Call("setBackgroundColor", unchecked((int)0xFF10141C));

                        var settings = m_WebView.Call<AndroidJavaObject>("getSettings");
                        settings.Call("setJavaScriptEnabled", true);
                        settings.Call("setDomStorageEnabled", true);
                        settings.Call("setMediaPlaybackRequiresUserGesture", false);
                        settings.Call("setUseWideViewPort", true);
                        settings.Call("setLoadWithOverviewMode", true);

                        var client = new AndroidJavaObject("android.webkit.WebViewClient");
                        m_WebView.Call("setWebViewClient", client);

                        m_Dialog = new AndroidJavaObject("android.app.Dialog", m_Activity);
                        m_Dialog.Call<bool>("requestWindowFeature", 1);
                        var dlgWin = m_Dialog.Call<AndroidJavaObject>("getWindow");
                        dlgWin.Call("addFlags", 8 | 16 | 32 | 512);
                        dlgWin.Call("setDimAmount", 0f);
                        var attrs = dlgWin.Call<AndroidJavaObject>("getAttributes");
                        attrs.Set("x", 0);
                        attrs.Set("y", 0);
                        attrs.Set("width", TexWidth);
                        attrs.Set("height", TexHeight);
                        attrs.Set("alpha", 0.01f);
                        dlgWin.Call("setAttributes", attrs);

                        var lp = new AndroidJavaObject("android.view.ViewGroup$LayoutParams", TexWidth, TexHeight);
                        m_Dialog.Call("setContentView", m_WebView, lp);
                        m_Dialog.Call("show");
                        dlgWin.Call("setLayout", TexWidth, TexHeight);

                        var bmpClass = new AndroidJavaClass("android.graphics.Bitmap");
                        var cfgClass = new AndroidJavaClass("android.graphics.Bitmap$Config");
                        var argb8888 = cfgClass.GetStatic<AndroidJavaObject>("ARGB_8888");
                        m_Bitmap = bmpClass.CallStatic<AndroidJavaObject>("createBitmap", TexWidth, TexHeight, argb8888);

                        m_WebView.Call("loadUrl", url);
                    }
                    catch (Exception inner)
                    {
                        if (m_UrlLabel != null)
                            m_UrlLabel.text = "WV: " + inner.GetType().Name;
                    }
                }));
            }
            catch (Exception e)
            {
                if (m_UrlLabel != null)
                    m_UrlLabel.text = "Init: " + e.GetType().Name;
            }
#endif
        }
        
        void LoadUrl(string url)
        {
            m_CurrentUrl = url;
            if (m_UrlLabel != null)
                m_UrlLabel.text = url.Replace("https://", "").Replace("www.", "");

#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
            {
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    m_WebView.Call("loadUrl", url);
                }));
            }
#endif
        }

        void GoBack()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    if (m_WebView.Call<bool>("canGoBack"))
                        m_WebView.Call("goBack");
                }));
#endif
        }

        void GoForward()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    if (m_WebView.Call<bool>("canGoForward"))
                        m_WebView.Call("goForward");
                }));
#endif
        }

        void ScrollWeb(int direction)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
            {
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        using (var sysClock = new AndroidJavaClass("android.os.SystemClock"))
                        using (var motionEvent = new AndroidJavaClass("android.view.MotionEvent"))
                        {
                            long now = sysClock.CallStatic<long>("uptimeMillis");
                            float cx = TexWidth * 0.5f;
                            float startY = TexHeight * 0.55f;
                            float endY = startY + (direction * 240f);

                            var down = motionEvent.CallStatic<AndroidJavaObject>("obtain", now, now, 0, cx, startY, 0);
                            m_WebView.Call<bool>("dispatchTouchEvent", down);
                            down.Call("recycle");

                            for (int i = 1; i <= 4; i++)
                            {
                                float y = Mathf.Lerp(startY, endY, i / 4f);
                                var move = motionEvent.CallStatic<AndroidJavaObject>("obtain", now, now + i * 15, 2, cx, y, 0);
                                m_WebView.Call<bool>("dispatchTouchEvent", move);
                                move.Call("recycle");
                            }

                            var up = motionEvent.CallStatic<AndroidJavaObject>("obtain", now, now + 75, 1, cx, endY, 0);
                            m_WebView.Call<bool>("dispatchTouchEvent", up);
                            up.Call("recycle");
                        }
                    }
                    catch { }
                }));
            }
#endif
        }

        void SendTouchClick(int x, int y)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
            {
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (var sysClock = new AndroidJavaClass("android.os.SystemClock"))
                    using (var motionEvent = new AndroidJavaClass("android.view.MotionEvent"))
                    {
                        long now = sysClock.CallStatic<long>("uptimeMillis");
                        var down = motionEvent.CallStatic<AndroidJavaObject>("obtain", now, now, 0, (float)x, (float)y, 0);
                        var up = motionEvent.CallStatic<AndroidJavaObject>("obtain", now, now + 40, 1, (float)x, (float)y, 0);
                        m_WebView.Call<bool>("dispatchTouchEvent", down);
                        m_WebView.Call<bool>("dispatchTouchEvent", up);
                        down.Call("recycle");
                        up.Call("recycle");
                    }
                }));
            }
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        void CaptureWebViewPixelCopy()
        {
            if (m_Activity == null || m_Dialog == null || m_WebView == null || m_Bitmap == null || m_Handler == null)
                return;

            m_CopyInFlight = true;
            m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    var dlgWin = m_Dialog.Call<AndroidJavaObject>("getWindow");
                    var srcRect = new AndroidJavaObject("android.graphics.Rect", 0, 0, TexWidth, TexHeight);
                    using (var pixelCopy = new AndroidJavaClass("android.view.PixelCopy"))
                    {
                        pixelCopy.CallStatic("request", dlgWin, srcRect, m_Bitmap, m_CopyListener, m_Handler);
                    }
                }
                catch
                {
                    m_CopyInFlight = false;
                }
            }));
        }

        internal void OnPixelCopyComplete(int copyResult)
        {
            try
            {
                if (copyResult == 0 && m_Bitmap != null)
                {
                    using (var byteBufferClass = new AndroidJavaClass("java.nio.ByteBuffer"))
                    {
                        int byteCount = TexWidth * TexHeight * 4;
                        var buf = byteBufferClass.CallStatic<AndroidJavaObject>("allocate", byteCount);
                        m_Bitmap.Call("copyPixelsToBuffer", buf);
                        var arr = buf.Call<byte[]>("array");
                        if (arr != null && arr.Length == byteCount)
                        {
                            m_PixelBuffer = arr;
                            m_FrameReady = true;
                        }
                    }
                }
            }
            catch { }
            finally
            {
                m_CopyInFlight = false;
            }
        }

        class PixelCopyListenerProxy : AndroidJavaProxy
        {
            readonly BrowserDemo m_Owner;
            public PixelCopyListenerProxy(BrowserDemo owner)
                : base("android.view.PixelCopy$OnPixelCopyFinishedListener")
            {
                m_Owner = owner;
            }
            public void onPixelCopyFinished(int copyResult) => m_Owner?.OnPixelCopyComplete(copyResult);
        }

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
