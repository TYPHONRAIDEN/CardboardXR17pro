using System;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CardboardXR.Demos.Browser
{
    public class BrowserDemo : Demo
    {
        const int TexWidth = 1280;
        const int TexHeight = 720;

        Transform m_WindowRoot;
        RawImage m_ScreenImage;
        Texture2D m_WebTexture;
        Text m_UrlLabel;
        GameObject m_KeyboardPanel;
        Text m_TypedUrlText;
        string m_TypedBuffer = "https://";
        string m_CurrentUrl = "https://youtube.com";

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject m_WebView;
        AndroidJavaObject m_Container;
        AndroidJavaObject m_Activity;
        AndroidJavaObject m_Bitmap;
        AndroidJavaObject m_Canvas;
        byte[] m_PixelBuffer;
        bool m_FrameReady;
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
                var ct = m_Container;
                m_WebView = null;
                m_Container = null;
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        if (ct != null)
                        {
                            var parent = ct.Call<AndroidJavaObject>("getParent");
                            if (parent != null)
                                parent.Call("removeView", ct);
                        }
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
            rt.sizeDelta = new Vector2(1320f, 860f);
            canvasGo.transform.localScale = Vector3.one * 0.0012f;

            var bg = canvasGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.12f, 0.96f);

            var screenGo = new GameObject("WebScreen");
            screenGo.transform.SetParent(canvasGo.transform, false);
            var screenRt = screenGo.AddComponent<RectTransform>();
            screenRt.anchoredPosition = new Vector2(0f, -25f);
            screenRt.sizeDelta = new Vector2(1280f, 720f);

            m_WebTexture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false);
            m_ScreenImage = screenGo.AddComponent<RawImage>();
            m_ScreenImage.texture = m_WebTexture;
            m_ScreenImage.color = Color.white;

            var trigger = screenGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(data => OnScreenPointerClick((PointerEventData)data));
            trigger.triggers.Add(entry);

            CreateButton(canvasGo.transform, "<", -595f, 385f, 65f, 58f, () => GoBack());
            CreateButton(canvasGo.transform, ">", -520f, 385f, 65f, 58f, () => GoForward());
            CreateButton(canvasGo.transform, "Reload", -420f, 385f, 110f, 58f, () => LoadUrl(m_CurrentUrl));
            CreateButton(canvasGo.transform, "YouTube", -290f, 385f, 125f, 58f, () => LoadUrl("https://youtube.com"));
            CreateButton(canvasGo.transform, "Google", -155f, 385f, 115f, 58f, () => LoadUrl("https://google.com"));
            CreateButton(canvasGo.transform, "Keyboard", -25f, 385f, 125f, 58f, () => ToggleVrKeyboard());
            CreateButton(canvasGo.transform, "Center", 285f, 385f, 110f, 58f, () => RecenterWindow());
            CreateButton(canvasGo.transform, "Up", 405f, 385f, 105f, 58f, () => ScrollWeb(-450));
            CreateButton(canvasGo.transform, "Down", 525f, 385f, 115f, 58f, () => ScrollWeb(450));

            var urlGo = new GameObject("UrlText");
            urlGo.transform.SetParent(canvasGo.transform, false);
            var urlRt = urlGo.AddComponent<RectTransform>();
            urlRt.anchoredPosition = new Vector2(130f, 385f);
            urlRt.sizeDelta = new Vector2(170f, 55f);
            m_UrlLabel = urlGo.AddComponent<Text>();
            m_UrlLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_UrlLabel.fontSize = 18;
            m_UrlLabel.alignment = TextAnchor.MiddleLeft;
            m_UrlLabel.color = new Color(0.8f, 0.85f, 0.95f, 1f);
            m_UrlLabel.text = "https://youtube.com";

            var urlTrigger = urlGo.AddComponent<EventTrigger>();
            var urlClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            urlClick.callback.AddListener(_ => ToggleVrKeyboard());
            urlTrigger.triggers.Add(urlClick);

            BuildVrKeyboard(canvasGo.transform);

            var grabGo = new GameObject("VisionGrabBar");
            grabGo.transform.SetParent(m_WindowRoot, false);
            grabGo.transform.localPosition = new Vector3(0f, -0.56f, 0f);
            var grabCanvas = grabGo.AddComponent<Canvas>();
            grabCanvas.renderMode = RenderMode.WorldSpace;
            var grabRt = grabGo.GetComponent<RectTransform>();
            grabRt.sizeDelta = new Vector2(420f, 32f);
            grabGo.transform.localScale = Vector3.one * 0.0012f;
            var pillImg = grabGo.AddComponent<Image>();
            pillImg.color = new Color(0.92f, 0.94f, 0.98f, 1f);

            var grabCol = grabGo.AddComponent<BoxCollider>();
            grabCol.size = new Vector3(420f, 32f, 30f);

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
            var clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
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
            txt.fontSize = 21;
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

            if (m_WebView != null && Time.unscaledTime >= m_NextCaptureTime)
            {
                m_NextCaptureTime = Time.unscaledTime + (1f / 20f);
                CaptureWebViewFrame();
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
                        using (var wvClass = new AndroidJavaClass("android.webkit.WebView"))
                        {
                            wvClass.CallStatic("enableSlowWholeDocumentDraw");
                        }

                        m_WebView = new AndroidJavaObject("android.webkit.WebView", m_Activity);
                        m_WebView.Call("setLayerType", 1, null);
                        m_WebView.Call("setBackgroundColor", unchecked((int)0xFF10141C));

                        var settings = m_WebView.Call<AndroidJavaObject>("getSettings");
                        settings.Call("setJavaScriptEnabled", true);
                        settings.Call("setDomStorageEnabled", true);
                        settings.Call("setMediaPlaybackRequiresUserGesture", false);
                        settings.Call("setUserAgentString",
                            "Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Mobile Safari/537.36");

                        var client = new AndroidJavaObject("android.webkit.WebViewClient");
                        m_WebView.Call("setWebViewClient", client);

                        m_Container = new AndroidJavaObject("android.widget.FrameLayout", m_Activity);
                        m_Container.Call("setAlpha", 0.01f);
                        var lp = new AndroidJavaObject("android.widget.FrameLayout$LayoutParams", TexWidth, TexHeight);
                        m_Container.Call("addView", m_WebView, lp);

                        var rootLp = new AndroidJavaObject("android.view.ViewGroup$LayoutParams", TexWidth, TexHeight);
                        m_Activity.Call("addContentView", m_Container, rootLp);

                        int specW = (TexWidth & 0x3FFFFFFF) | (1 << 30);
                        int specH = (TexHeight & 0x3FFFFFFF) | (1 << 30);
                        m_WebView.Call("measure", specW, specH);
                        m_WebView.Call("layout", 0, 0, TexWidth, TexHeight);

                        var bmpClass = new AndroidJavaClass("android.graphics.Bitmap");
                        var cfgClass = new AndroidJavaClass("android.graphics.Bitmap$Config");
                        var argb8888 = cfgClass.GetStatic<AndroidJavaObject>("ARGB_8888");
                        m_Bitmap = bmpClass.CallStatic<AndroidJavaObject>("createBitmap", TexWidth, TexHeight, argb8888);
                        m_Canvas = new AndroidJavaObject("android.graphics.Canvas", m_Bitmap);

                        m_WebView.Call("loadUrl", url);
                        if (m_UrlLabel != null)
                            m_UrlLabel.text = "youtube.com";
                    }
                    catch (Exception inner)
                    {
                        if (m_UrlLabel != null)
                            m_UrlLabel.text = "WV Err: " + inner.GetType().Name;
                    }
                }));
            }
            catch (Exception e)
            {
                if (m_UrlLabel != null)
                    m_UrlLabel.text = "Init Err: " + e.GetType().Name;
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

        void ScrollWeb(int dy)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    m_WebView.Call("scrollBy", 0, dy);
                }));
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
        void CaptureWebViewFrame()
        {
            if (m_Activity == null || m_WebView == null || m_Bitmap == null || m_Canvas == null)
                return;

            m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    m_Canvas.Call("save");
                    m_Canvas.Call("scale", 1f, -1f, TexWidth * 0.5f, TexHeight * 0.5f);
                    m_WebView.Call("draw", m_Canvas);
                    m_Canvas.Call("restore");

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
                catch { }
            }));
        }
#endif
    }
}
