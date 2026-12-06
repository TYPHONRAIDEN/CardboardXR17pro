using System;
using System.Collections;
using UnityEngine.Video;
using UnityEngine.Networking;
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
        VideoPlayer m_VideoPlayer;
        RenderTexture m_VideoRT;
        bool m_IsPlaying3D;
        float m_NextCopyTime;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject m_Bridge;
        AndroidJavaObject m_Activity;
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
            if (m_Bridge != null)
            {
                try { m_Bridge.Call("destroy"); } catch { }
                m_Bridge = null;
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
            rt.sizeDelta = new Vector2(1320f, 845f);
            canvasGo.transform.localScale = Vector3.one * 0.0012f;

            var bg = canvasGo.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.12f, 0.96f);

            var screenGo = new GameObject("WebScreen");
            screenGo.transform.SetParent(canvasGo.transform, false);
            var screenRt = screenGo.AddComponent<RectTransform>();
            screenRt.anchoredPosition = new Vector2(0f, -48f);
            screenRt.sizeDelta = new Vector2(1300f, 732f);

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
            CreateButton(canvasGo.transform, "Play 3D", 102f, 392f, 92f, 84f, () => TogglePlay3D());
            CreateButton(canvasGo.transform, "-", 185f, 392f, 48f, 84f, () => ResizeWindow(-0.2f));
            CreateButton(canvasGo.transform, "+", 240f, 392f, 48f, 84f, () => ResizeWindow(0.2f));
            CreateButton(canvasGo.transform, "Center", 328f, 392f, 98f, 84f, () => RecenterWindow());
            CreateButton(canvasGo.transform, "Up", 435f, 392f, 88f, 84f, () => ScrollWeb(1));
            CreateButton(canvasGo.transform, "Down", 542f, 392f, 98f, 84f, () => ScrollWeb(-1));

            var urlGo = new GameObject("UrlText");
            urlGo.transform.SetParent(canvasGo.transform, false);
            var urlRt = urlGo.AddComponent<RectTransform>();
            urlRt.anchoredPosition = new Vector2(8f, 392f);
            urlRt.sizeDelta = new Vector2(92f, 80f);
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
        
        void TogglePlay3D()
        {
            if (m_IsPlaying3D)
            {
                StopPlay3D();
                return;
            }

            string activeUrl = m_CurrentUrl;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (m_Bridge != null)
            {
                try { activeUrl = m_Bridge.Call<string>("getCurrentUrl"); } catch { }
            }
#endif
            StartCoroutine(PlayYouTube3DCoroutine(activeUrl));
        }

        void StopPlay3D()
        {
            m_IsPlaying3D = false;
            if (m_VideoPlayer != null)
                m_VideoPlayer.Stop();
            if (m_ScreenImage != null && m_WebTexture != null)
                m_ScreenImage.texture = m_WebTexture;
            if (m_UrlLabel != null)
                m_UrlLabel.text = m_CurrentUrl.Replace("https://", "").Replace("www.", "");
        }

        IEnumerator PlayYouTube3DCoroutine(string pageUrl)
        {
            if (m_UrlLabel != null)
                m_UrlLabel.text = "Loading 3D video...";

            if (pageUrl.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                pageUrl.Contains(".m3u8"))
            {
                StartNativeVideo(pageUrl);
                yield break;
            }

            string videoId = ExtractYouTubeId(pageUrl);
            if (string.IsNullOrEmpty(videoId))
            {
                if (m_UrlLabel != null)
                    m_UrlLabel.text = "Open a video first";
                yield break;
            }

            string[] pipedMirrors =
            {
                "https://pipedapi." + "kavin.rocks/streams/" + videoId,
                "https://pipedapi." + "adminforge.de/streams/" + videoId,
                "https://api.piped." + "private.coffee/streams/" + videoId
            };

            string streamUrl = null;
            foreach (string api in pipedMirrors)
            {
                using (var req = UnityWebRequest.Get(api))
                {
                    req.timeout = 8;
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        streamUrl = ParseStreamUrlFromJson(req.downloadHandler.text);
                        if (!string.IsNullOrEmpty(streamUrl))
                            break;
                    }
                }
            }

            if (string.IsNullOrEmpty(streamUrl))
            {
                if (m_UrlLabel != null)
                    m_UrlLabel.text = "Stream unavailable";
                yield break;
            }

            StartNativeVideo(streamUrl);
        }

        void StartNativeVideo(string streamUrl)
        {
            if (m_VideoRT == null)
            {
                m_VideoRT = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
                m_VideoRT.Create();
            }

            if (m_VideoPlayer == null)
            {
                m_VideoPlayer = gameObject.AddComponent<VideoPlayer>();
                m_VideoPlayer.playOnAwake = false;
                m_VideoPlayer.renderMode = VideoRenderMode.RenderTexture;
                m_VideoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
                m_VideoPlayer.isLooping = false;
            }

            m_VideoPlayer.targetTexture = m_VideoRT;
            m_VideoPlayer.source = VideoSource.Url;
            m_VideoPlayer.url = streamUrl;
            m_VideoPlayer.Prepare();
            m_VideoPlayer.prepareCompleted += OnVideoPrepared;
        }

        void OnVideoPrepared(VideoPlayer vp)
        {
            vp.prepareCompleted -= OnVideoPrepared;
            m_IsPlaying3D = true;
            if (m_ScreenImage != null)
                m_ScreenImage.texture = m_VideoRT;
            if (m_UrlLabel != null)
                m_UrlLabel.text = "3D Playing (tap Play 3D to exit)";
            vp.Play();
        }

        static string ExtractYouTubeId(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            int vIdx = url.IndexOf("v=", StringComparison.Ordinal);
            if (vIdx >= 0)
            {
                string sub = url.Substring(vIdx + 2);
                int amp = sub.IndexOf('&');
                return amp >= 0 ? sub.Substring(0, amp) : sub;
            }
            int shortIdx = url.IndexOf("youtu.be/", StringComparison.Ordinal);
            if (shortIdx >= 0)
            {
                string sub = url.Substring(shortIdx + 9);
                int q = sub.IndexOfAny(new[] { '?', '&', '/' });
                return q >= 0 ? sub.Substring(0, q) : sub;
            }
            return null;
        }

        static string ParseStreamUrlFromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int hlsIdx = json.IndexOf("\"hls\":\"", StringComparison.Ordinal);
            if (hlsIdx >= 0)
            {
                int start = hlsIdx + 7;
                int end = json.IndexOf('"', start);
                if (end > start)
                {
                    string hls = json.Substring(start, end - start).Replace("\\/", "/");
                    if (hls.StartsWith("http")) return hls;
                }
            }
            int urlIdx = json.IndexOf("\"url\":\"https://", StringComparison.Ordinal);
            if (urlIdx >= 0)
            {
                int start = urlIdx + 7;
                int end = json.IndexOf('"', start);
                if (end > start)
                    return json.Substring(start, end - start).Replace("\\/", "/");
            }
            return null;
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
            if (m_Bridge != null && !m_IsPlaying3D)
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
                    m_NextCopyTime = Time.unscaledTime + 0.042f;
                    m_Bridge.Call("requestFrame");
                }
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

                m_Bridge = new AndroidJavaObject(
                    "com.cardboardxr.browser.WebSurfaceBridge",
                    m_Activity,
                    TexWidth,
                    TexHeight,
                    url);
            }
            catch (Exception e)
            {
                if (m_UrlLabel != null)
                    m_UrlLabel.text = "WV: " + e.GetType().Name;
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
            m_Bridge?.Call("sendSwipe", direction);
#endif
        }

        void SendTouchClick(int x, int y)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            m_Bridge?.Call("sendClick", (float)x, (float)y);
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
