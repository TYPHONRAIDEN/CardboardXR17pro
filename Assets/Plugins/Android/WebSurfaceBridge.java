package com.cardboardxr.browser;

import android.app.Activity;
import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.media.AudioManager;
import android.os.SystemClock;
import android.view.MotionEvent;
import android.view.View;
import android.webkit.WebChromeClient;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;

import java.nio.ByteBuffer;

public class WebSurfaceBridge {
    private final Activity activity;
    private final int width;
    private final int height;
    private WebView webView;
    private Bitmap bitmap;
    private Canvas bitmapCanvas;
    private volatile byte[] latestFrame;
    private volatile boolean hasFrame = false;
    private volatile String currentUrl;

    public WebSurfaceBridge(final Activity activity, final int width, final int height, final String initialUrl) {
        this.activity = activity;
        this.width = width;
        this.height = height;
        this.currentUrl = initialUrl;

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    AudioManager am = (AudioManager) activity.getSystemService(Context.AUDIO_SERVICE);
                    if (am != null) {
                        am.requestAudioFocus(null, AudioManager.STREAM_MUSIC, AudioManager.AUDIOFOCUS_GAIN);
                    }

                    bitmap = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);
                    bitmapCanvas = new Canvas(bitmap);

                    webView = new WebView(activity);
                    webView.setBackgroundColor(0xFF10141C);
                    webView.setInitialScale(38);

                    WebSettings settings = webView.getSettings();
                    settings.setJavaScriptEnabled(true);
                    settings.setDomStorageEnabled(true);
                    settings.setMediaPlaybackRequiresUserGesture(false);
                    settings.setUseWideViewPort(true);
                    settings.setLoadWithOverviewMode(true);
                    settings.setSupportZoom(false);
                    settings.setBuiltInZoomControls(false);
                    settings.setTextZoom(100);
                    settings.setUserAgentString(
                        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36"
                    );

                    webView.setWebViewClient(new WebViewClient() {
                        @Override
                        public boolean shouldOverrideUrlLoading(WebView view, String url) {
                            if (url == null) return true;
                            if (!url.startsWith("http://") && !url.startsWith("https://")) {
                                return true;
                            }
                            currentUrl = url;
                            return false;
                        }

                        @Override
                        public void doUpdateVisitedHistory(WebView view, String url, boolean isReload) {
                            if (url != null && url.startsWith("http")) {
                                currentUrl = url;
                            }
                            view.onResume();
                        }

                        @Override
                        public void onPageFinished(WebView view, String url) {
                            view.setInitialScale(38);
                            view.evaluateJavascript(
                                "(function(){try{Object.defineProperty(navigator,'platform',{get:function(){return 'Win32';}});}catch(e){}var m=document.querySelector('meta[name=viewport]');if(!m){m=document.createElement('meta');m.name='viewport';document.head.appendChild(m);}m.content='width=1280,initial-scale=0.667,maximum-scale=0.667,user-scalable=no';})();",
                                null
                            );
                            view.onResume();
                        }
                    });
                    webView.setWebChromeClient(new WebChromeClient());

                    int wSpec = View.MeasureSpec.makeMeasureSpec(width, View.MeasureSpec.EXACTLY);
                    int hSpec = View.MeasureSpec.makeMeasureSpec(height, View.MeasureSpec.EXACTLY);
                    webView.measure(wSpec, hSpec);
                    webView.layout(0, 0, width, height);

                    webView.onResume();
                    webView.resumeTimers();
                    webView.loadUrl(initialUrl);
                } catch (Exception ignored) {
                }
            }
        });
    }
    public void requestFrame() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView == null || bitmap == null || bitmapCanvas == null) return;
                try {
                    int vw = webView.getWidth() > 0 ? webView.getWidth() : width;
                    int vh = webView.getHeight() > 0 ? webView.getHeight() : height;
                    if (vw != width || vh != height) {
                        int wSpec = View.MeasureSpec.makeMeasureSpec(width, View.MeasureSpec.EXACTLY);
                        int hSpec = View.MeasureSpec.makeMeasureSpec(height, View.MeasureSpec.EXACTLY);
                        webView.measure(wSpec, hSpec);
                        webView.layout(0, 0, width, height);
                        vw = webView.getWidth() > 0 ? webView.getWidth() : width;
                        vh = webView.getHeight() > 0 ? webView.getHeight() : height;
                    }
                    bitmap.eraseColor(0xFF10141C);
                    bitmapCanvas.save();
                    bitmapCanvas.scale((float) width / vw, (float) height / vh);
                    bitmapCanvas.translate(-webView.getScrollX(), -webView.getScrollY());
                    webView.draw(bitmapCanvas);
                    bitmapCanvas.restore();

                    ByteBuffer buf = ByteBuffer.allocate(width * height * 4);
                    bitmap.copyPixelsToBuffer(buf);
                    latestFrame = buf.array();
                    hasFrame = true;
                } catch (Exception ignored) {
                }
            }
        });
    }

    public boolean hasNewFrame() {
        return hasFrame;
    }

    public byte[] consumeFrame() {
        hasFrame = false;
        return latestFrame;
    }

    public void loadUrl(final String url) {
        currentUrl = url;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView != null) {
                    webView.onResume();
                    webView.loadUrl(url);
                }
            }
        });
    }

    public void goBack() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView != null && webView.canGoBack()) {
                    webView.goBack();
                }
            }
        });
    }

    public void goForward() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView != null && webView.canGoForward()) {
                    webView.goForward();
                }
            }
        });
    }

    public void scrollBy(final int dx, final int dy) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView != null) {
                    webView.scrollBy(dx, dy);
                }
            }
        });
    }
    private volatile String extractedVideoUrl = "";

    public void sendClick(final float normX, final float normY) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView == null) return;
                webView.onResume();
                webView.requestFocus();
                String js = "(function(){" +
                    "var w=document.documentElement.clientWidth||window.innerWidth;" +
                    "var h=document.documentElement.clientHeight||window.innerHeight;" +
                    "var x=" + normX + "*w;" +
                    "var y=" + normY + "*h;" +
                    "var dot=document.createElement('div');" +
                    "dot.style.cssText='position:fixed;left:'+(x-8)+'px;top:'+(y-8)+'px;width:16px;height:16px;border-radius:50%;background:rgba(255,40,40,0.85);z-index:999999;pointer-events:none;';" +
                    "document.body.appendChild(dot);setTimeout(function(){dot.remove();},600);" +
                    "var el=document.elementFromPoint(x,y);" +
                    "if(!el)return;" +
                    "var target=el.closest('a,button,[role=\"button\"],[tabindex],input,select,textarea,ytd-thumbnail,ytm-media-item')||el;" +
                    "['mousedown','mouseup','click'].forEach(function(t){" +
                    "target.dispatchEvent(new MouseEvent(t,{view:window,bubbles:true,cancelable:true,clientX:x,clientY:y}));" +
                    "});" +
                    "if(target.focus)target.focus();" +
                    "})();";
                webView.evaluateJavascript(js, null);
            }
        });
    }

    public void queryYoutubeMp4Url() {
        extractedVideoUrl = "";
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView == null) return;
                String js = "(function(){" +
                    "try{" +
                    "var p=window.ytInitialPlayerResponse;" +
                    "if(p&&p.streamingData&&p.streamingData.formats){" +
                    "var fmts=p.streamingData.formats;" +
                    "for(var i=fmts.length-1;i>=0;i--){if(fmts[i].url)return fmts[i].url;}" +
                    "}" +
                    "var v=document.querySelector('video');" +
                    "if(v){var u=v.currentSrc||v.src||'';if(u&&!u.startsWith('blob:'))return u;}" +
                    "}catch(e){}return '';" +
                    "})();";
                webView.evaluateJavascript(js, new android.webkit.ValueCallback<String>() {
                    @Override
                    public void onReceiveValue(String value) {
                        if (value != null && value.length() > 2) {
                            extractedVideoUrl = value.replace("\"", "");
                        }
                    }
                });
            }
        });
    }

    public String getExtractedVideoUrl() {
        return extractedVideoUrl;
    }

    public String getCurrentUrl() {
        return currentUrl;
    }

    public void destroy() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    if (webView != null) {
                        webView.destroy();
                        webView = null;
                    }
                    if (bitmap != null) {
                        bitmap.recycle();
                        bitmap = null;
                    }
                } catch (Exception ignored) {
                }
            }
        });
    }
}
