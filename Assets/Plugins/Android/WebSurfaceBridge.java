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

    public void sendClick(final float normX, final float normY) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView == null) return;
                webView.onResume();
                webView.requestFocus();
                float cx = Math.max(0f, Math.min(width - 1f, normX * width));
                float cy = Math.max(0f, Math.min(height - 1f, normY * height));
                long now = SystemClock.uptimeMillis();
                MotionEvent down = MotionEvent.obtain(now, now, MotionEvent.ACTION_DOWN, cx, cy, 0);
                down.setSource(android.view.InputDevice.SOURCE_TOUCHSCREEN);
                MotionEvent up = MotionEvent.obtain(now, now + 50, MotionEvent.ACTION_UP, cx, cy, 0);
                up.setSource(android.view.InputDevice.SOURCE_TOUCHSCREEN);
                webView.dispatchTouchEvent(down);
                webView.dispatchTouchEvent(up);
                down.recycle();
                up.recycle();

                String js = "(function(){" +
                    "var x=" + normX + "*window.innerWidth;" +
                    "var y=" + normY + "*window.innerHeight;" +
                    "var el=document.elementFromPoint(x,y);" +
                    "if(!el)return;" +
                    "var clickable=el.closest('a,button,[role=\"button\"],[tabindex],input,select,textarea')||el;" +
                    "clickable.focus&&clickable.focus();" +
                    "clickable.click&&clickable.click();" +
                    "})();";
                webView.evaluateJavascript(js, null);
            }
        });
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
