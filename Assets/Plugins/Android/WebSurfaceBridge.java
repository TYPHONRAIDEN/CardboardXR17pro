package com.cardboardxr.browser;

import android.app.Activity;
import android.app.Dialog;
import android.content.Context;
import android.graphics.SurfaceTexture;
import android.media.AudioManager;
import android.os.SystemClock;
import android.view.MotionEvent;
import android.view.Surface;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.WebChromeClient;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;

public class WebSurfaceBridge {
    private final Activity activity;
    private final int width;
    private final int height;
    private Dialog dialog;
    private SurfaceWebView webView;
    private SurfaceTexture surfaceTexture;
    private Surface surface;
    private volatile boolean frameAvailable = false;
    private volatile String currentUrl;

    private class SurfaceWebView extends WebView {
        public SurfaceWebView(Context context) {
            super(context);
        }

        @Override
        protected void onDraw(android.graphics.Canvas canvas) {
            if (surface != null && surface.isValid()) {
                try {
                    android.graphics.Canvas surfaceCanvas = surface.lockHardwareCanvas();
                    if (surfaceCanvas != null) {
                        surfaceCanvas.save();
                        surfaceCanvas.scale(
                            (float) width / Math.max(1, getWidth()),
                            (float) height / Math.max(1, getHeight())
                        );
                        super.onDraw(surfaceCanvas);
                        surfaceCanvas.restore();
                        surface.unlockCanvasAndPost(surfaceCanvas);
                    }
                } catch (Exception ignored) {
                }
            }
            super.onDraw(canvas);
        }
    }

    public WebSurfaceBridge(final Activity activity, final int width, final int height, final int unityTexId, final String initialUrl) {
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

                    surfaceTexture = new SurfaceTexture(unityTexId);
                    surfaceTexture.setDefaultBufferSize(width, height);
                    surfaceTexture.setOnFrameAvailableListener(new SurfaceTexture.OnFrameAvailableListener() {
                        @Override
                        public void onFrameAvailable(SurfaceTexture st) {
                            frameAvailable = true;
                        }
                    });
                    surface = new Surface(surfaceTexture);

                    webView = new SurfaceWebView(activity);
                    configureWebView(webView);

                    dialog = new Dialog(activity);
                    dialog.requestWindowFeature(Window.FEATURE_NO_TITLE);
                    Window dlgWin = dialog.getWindow();
                    if (dlgWin != null) {
                        dlgWin.addFlags(
                            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE |
                            WindowManager.LayoutParams.FLAG_NOT_TOUCHABLE |
                            WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN |
                            WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS
                        );
                        dlgWin.setDimAmount(0f);
                        WindowManager.LayoutParams attrs = dlgWin.getAttributes();
                        attrs.x = 0;
                        attrs.y = 0;
                        attrs.width = width;
                        attrs.height = height;
                        attrs.alpha = 0.01f;
                        dlgWin.setAttributes(attrs);
                    }

                    FrameLayout root = new FrameLayout(activity);
                    root.addView(webView, new FrameLayout.LayoutParams(width, height));
                    dialog.setContentView(root, new ViewGroup.LayoutParams(width, height));
                    dialog.show();
                    if (dlgWin != null) {
                        dlgWin.setLayout(width, height);
                    }

                    webView.onResume();
                    webView.resumeTimers();
                    webView.loadUrl(initialUrl);
                } catch (Exception ignored) {
                }
            }
        });
    }

    private void configureWebView(WebView wv) {
        wv.setBackgroundColor(0xFF10141C);
        wv.setInitialScale(0);
        WebSettings settings = wv.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setMediaPlaybackRequiresUserGesture(false);
        settings.setUseWideViewPort(true);
        settings.setLoadWithOverviewMode(true);
        settings.setSupportZoom(false);
        settings.setBuiltInZoomControls(false);

        wv.setWebViewClient(new WebViewClient() {
            @Override
            public boolean shouldOverrideUrlLoading(WebView view, String url) {
                currentUrl = url;
                return false;
            }

            @Override
            public void doUpdateVisitedHistory(WebView view, String url, boolean isReload) {
                if (url != null && !url.isEmpty()) {
                    currentUrl = url;
                }
                view.onResume();
            }
        });

        wv.setWebChromeClient(new WebChromeClient());
    }

    public boolean updateSurfaceTexture() {
        if (frameAvailable && surfaceTexture != null) {
            frameAvailable = false;
            try {
                surfaceTexture.updateTexImage();
                return true;
            } catch (Exception ignored) {
            }
        }
        if (webView != null) {
            webView.postInvalidate();
        }
        return false;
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
                int w = webView.getWidth() > 0 ? webView.getWidth() : width;
                int h = webView.getHeight() > 0 ? webView.getHeight() : height;
                float cx = Math.max(0f, Math.min(w - 1f, normX * w));
                float cy = Math.max(0f, Math.min(h - 1f, normY * h));
                long now = SystemClock.uptimeMillis();
                MotionEvent down = MotionEvent.obtain(now, now, MotionEvent.ACTION_DOWN, cx, cy, 0);
                MotionEvent up = MotionEvent.obtain(now, now + 45, MotionEvent.ACTION_UP, cx, cy, 0);
                webView.dispatchTouchEvent(down);
                webView.dispatchTouchEvent(up);
                down.recycle();
                up.recycle();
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
                    if (dialog != null) {
                        dialog.dismiss();
                        dialog = null;
                    }
                    if (webView != null) {
                        webView.destroy();
                        webView = null;
                    }
                    if (surface != null) {
                        surface.release();
                        surface = null;
                    }
                    if (surfaceTexture != null) {
                        surfaceTexture.release();
                        surfaceTexture = null;
                    }
                } catch (Exception ignored) {
                }
            }
        });
    }
}
