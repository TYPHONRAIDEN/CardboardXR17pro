using System;
using CardboardXR.Demos;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CardboardXR.Demos.Browser
{
    public class BrowserDemo : Demo
    {
        const int TexWidth = 1280;
        const int TexHeight = 720;

        Transform m_WindowRoot;
        Renderer m_ScreenRenderer;
        Texture2D m_WebTexture;
        Text m_UrlLabel;
        TouchScreenKeyboard m_Keyboard;
        string m_CurrentUrl = "https://youtube.com";

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject m_WebView;
        AndroidJavaObject m_Activity;
        AndroidJavaObject m_Bitmap;
        AndroidJavaObject m_Canvas;
        byte[] m_PixelBuffer;
        bool m_FrameReady;
        float m_NextCaptureTime;
#endif

        public override void OnDemoEnter(CoreServices core)
        {
            BuildVisionProWindow();
            InitWebView(m_CurrentUrl);
        }

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Activity != null && m_WebView != null)
            {
                var wv = m_WebView;
                m_WebView = null;
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try { wv.Call("destroy"); } catch { }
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
            rootGo.transform.position = new Vector3(0f, 1.35f, 1.25f);
            m_WindowRoot = rootGo.transform;

            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "GlassFrame";
            frame.transform.SetParent(m_WindowRoot, false);
            frame.transform.localPosition = new Vector3(0f, 0f, 0.015f);
            frame.transform.localScale = new Vector3(1.34f, 0.78f, 0.012f);
            var frameMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            frameMat.color = new Color(0.08f, 0.09f, 0.12f, 0.95f);
            frame.GetComponent<Renderer>().material = frameMat;

            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "WebScreen";
            screen.transform.SetParent(m_WindowRoot, false);
            screen.transform.localPosition = Vector3.zero;
            screen.transform.localScale = new Vector3(1.28f, 0.72f, 1f);

            m_WebTexture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false);
            var screenMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            screenMat.mainTexture = m_WebTexture;
            m_ScreenRenderer = screen.GetComponent<Renderer>();
            m_ScreenRenderer.material = screenMat;

            var screenInteractable = screen.AddComponent<XRSimpleInteractable>();
            screenInteractable.selectEntered.AddListener(OnScreenClicked);

            var grabBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            grabBar.name = "VisionGrabBar";
            grabBar.transform.SetParent(m_WindowRoot, false);
            grabBar.transform.localPosition = new Vector3(0f, -0.44f, 0f);
            grabBar.transform.localScale = new Vector3(0.42f, 0.032f, 0.032f);
            var pillMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            pillMat.color = new Color(0.92f, 0.94f, 0.98f, 1f);
            grabBar.GetComponent<Renderer>().material = pillMat;

            var rb = rootGo.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
            var grab = rootGo.AddComponent<XRGrabInteractable>();
            grab.colliders.Add(grabBar.GetComponent<Collider>());
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;

            BuildToolbar();
        }

        void BuildToolbar()
        {
            var barGo = new GameObject("TopToolbar");
            barGo.transform.SetParent(m_WindowRoot, false);
            barGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);

            var canvas = barGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = barGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1280f, 90f);
            barGo.transform.localScale = Vector3.one * 0.001f;

            var bg = barGo.AddComponent<Image>();
            bg.color = new Color(0.11f, 0.12f, 0.16f, 0.92f);

            CreateButton(barGo.transform, "<", -560f, 70f, () => GoBack());
            CreateButton(barGo.transform, ">", -480f, 70f, () => GoForward());
            CreateButton(barGo.transform, "Reload", -375f, 110f, () => LoadUrl(m_CurrentUrl));
            CreateButton(barGo.transform, "YouTube", -240f, 130f, () => LoadUrl("https://youtube.com"));
            CreateButton(barGo.transform, "Google", -95f, 120f, () => LoadUrl("https://google.com"));
            CreateButton(barGo.transform, "Type URL", 55f, 150f, () => OpenUrlKeyboard());
            CreateButton(barGo.transform, "Scroll Up", 450f, 135f, () => ScrollWeb(-400));
            CreateButton(barGo.transform, "Scroll Dn", 590f, 135f, () => ScrollWeb(400));

            var urlGo = new GameObject("UrlText");
            urlGo.transform.SetParent(barGo.transform, false);
            var urlRt = urlGo.GetComponent<RectTransform>();
            urlRt.anchoredPosition = new Vector2(255f, 0f);
            urlRt.sizeDelta = new Vector2(220f, 60f);
            m_UrlLabel = urlGo.AddComponent<Text>();
            m_UrlLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_UrlLabel.fontSize = 20;
            m_UrlLabel.alignment = TextAnchor.MiddleLeft;
            m_UrlLabel.color = Color.white;
            m_UrlLabel.text = "youtube.com";
        }
        void CreateButton(Transform parent, string label, float xPos, float width, Action onClick)
        {
            var btnGo = new GameObject(label + "Btn");
            btnGo.transform.SetParent(parent, false);
            var rt = btnGo.AddComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(xPos, 0f);
            rt.sizeDelta = new Vector2(width, 62f);

            var img = btnGo.AddComponent<Image>();
            img.color = new Color(0.24f, 0.27f, 0.34f, 1f);

            var col = btnGo.AddComponent<BoxCollider>();
            col.size = new Vector3(width, 62f, 10f);

            var interactable = btnGo.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(_ => onClick?.Invoke());

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(btnGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var txt = txtGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 22;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = label;
        }

        void OnScreenClicked(SelectEnterEventArgs args)
        {
            if (m_ScreenRenderer == null)
                return;

            Vector3 worldHit = args.interactorObject.GetAttachTransform(args.interactableObject).position;
            if (args.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor ray &&
                ray.TryGetCurrent3DRaycastHit(out RaycastHit hit))
            {
                worldHit = hit.point;
            }

            Vector3 local = m_ScreenRenderer.transform.InverseTransformPoint(worldHit);
            float u = Mathf.Clamp01(local.x + 0.5f);
            float v = Mathf.Clamp01(0.5f - local.y);
            int px = Mathf.RoundToInt(u * TexWidth);
            int py = Mathf.RoundToInt(v * TexHeight);
            SendTouchClick(px, py);
        }

        void OpenUrlKeyboard()
        {
            m_Keyboard = TouchScreenKeyboard.Open(m_CurrentUrl, TouchScreenKeyboardType.URL);
        }

        void Update()
        {
            if (m_Keyboard != null && m_Keyboard.status == TouchScreenKeyboard.Status.Done)
            {
                string entered = m_Keyboard.text.Trim();
                m_Keyboard = null;
                if (!string.IsNullOrEmpty(entered))
                {
                    if (!entered.StartsWith("http://") && !entered.StartsWith("https://"))
                        entered = "https://" + entered;
                    LoadUrl(entered);
                }
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_FrameReady && m_PixelBuffer != null && m_WebTexture != null)
            {
                m_FrameReady = false;
                m_WebTexture.LoadRawTextureData(m_PixelBuffer);
                m_WebTexture.Apply(false);
            }

            if (m_WebView != null && Time.unscaledTime >= m_NextCaptureTime)
            {
                m_NextCaptureTime = Time.unscaledTime + (1f / 24f);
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
                    m_WebView = new AndroidJavaObject("android.webkit.WebView", m_Activity);
                    var settings = m_WebView.Call<AndroidJavaObject>("getSettings");
                    settings.Call("setJavaScriptEnabled", true);
                    settings.Call("setDomStorageEnabled", true);
                    settings.Call("setMediaPlaybackRequiresUserGesture", false);
                    settings.Call("setUserAgentString",
                        "Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Mobile Safari/537.36");

                    var client = new AndroidJavaObject("android.webkit.WebViewClient");
                    m_WebView.Call("setWebViewClient", client);

                    int measureSpec = (TexWidth & 0x3FFFFFFF) | (1 << 30);
                    int measureSpecH = (TexHeight & 0x3FFFFFFF) | (1 << 30);
                    m_WebView.Call("measure", measureSpec, measureSpecH);
                    m_WebView.Call("layout", 0, 0, TexWidth, TexHeight);

                    var bmpClass = new AndroidJavaClass("android.graphics.Bitmap");
                    var cfgClass = new AndroidJavaClass("android.graphics.Bitmap$Config");
                    var argb8888 = cfgClass.GetStatic<AndroidJavaObject>("ARGB_8888");
                    m_Bitmap = bmpClass.CallStatic<AndroidJavaObject>("createBitmap", TexWidth, TexHeight, argb8888);
                    m_Canvas = new AndroidJavaObject("android.graphics.Canvas", m_Bitmap);

                    m_WebView.Call("loadUrl", url);
                }));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BrowserDemo] WebView init error: " + e.Message);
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
                        m_WebView.Call("dispatchTouchEvent", down);
                        m_WebView.Call("dispatchTouchEvent", up);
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
                        var buf = byteBufferClass.CallStatic<AndroidJavaObject>("allocateDirect", byteCount);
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
