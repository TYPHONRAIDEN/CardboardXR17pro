package com.cardboardxr.browser;

import android.app.Activity;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.PorterDuff;
import android.graphics.SurfaceTexture;
import android.os.SystemClock;
import android.view.MotionEvent;
import android.view.Surface;
import android.view.View;
import android.view.ViewGroup;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;

public class WebSurfaceBridge {
    private final Activity activity;
    private final int width;
    private final int height;
    private WebView webView;
    private SurfaceTexture surfaceTexture;
    private Surface surface;
    private volatile boolean frameAvailable = false;

    public WebSurfaceBridge(Activity activity, int texId, int width, int height, final String initialUrl) {
        this.activity = activity;
        this.width = width;
        this.height = height;

        surfaceTexture = new SurfaceTexture(texId);
        surfaceTexture.setDefaultBufferSize(width, height);
        surfaceTexture.setOnFrameAvailableListener(new SurfaceTexture.OnFrameAvailableListener() {
            @Override
            public void onFrameAvailable(SurfaceTexture st) {
                frameAvailable = true;
            }
        });
        surface = new Surface(surfaceTexture);

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                webView = new WebView(activity) {
                    @Override
                    public void draw(Canvas canvas) {
                        if (surface != null && surface.isValid()) {
                            try {
                                Canvas sCanvas = surface.lockHardwareCanvas();
                                sCanvas.drawColor(Color.BLACK, PorterDuff.Mode.CLEAR);
                                super.draw(sCanvas);
                                surface.unlockCanvasAndPost(sCanvas);
                            } catch (Exception ignored) {
                            }
                        }
                    }
                };
                webView.setBackgroundColor(0xFF10141C);
                webView.setInitialScale(65);
                WebSettings settings = webView.getSettings();
                settings.setJavaScriptEnabled(true);
                settings.setDomStorageEnabled(true);
                settings.setMediaPlaybackRequiresUserGesture(false);
                settings.setUseWideViewPort(true);
                settings.setLoadWithOverviewMode(true);
                webView.setWebViewClient(new WebViewClient());

                FrameLayout container = new FrameLayout(activity);
                container.setAlpha(0.01f);
                container.addView(webView, new FrameLayout.LayoutParams(width, height));
                activity.addContentView(container, new ViewGroup.LayoutParams(width, height));
                webView.loadUrl(initialUrl);
            }
        });
    }

    public void updateTexture() {
        if (frameAvailable && surfaceTexture != null) {
            frameAvailable = false;
            try {
                surfaceTexture.updateTexImage();
            } catch (Exception ignored) {
            }
        }
        if (webView != null) {
            webView.postInvalidate();
        }
    }

    public void loadUrl(final String url) {
        if (webView != null) {
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    webView.loadUrl(url);
                }
            });
        }
    }

    public void goBack() {
        if (webView != null) {
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    if (webView.canGoBack()) webView.goBack();
                }
            });
        }
    }

    public void goForward() {
        if (webView != null) {
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    if (webView.canGoForward()) webView.goForward();
                }
            });
        }
    }

    public void sendClick(final float x, final float y) {
        if (webView != null) {
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    long now = SystemClock.uptimeMillis();
                    MotionEvent down = MotionEvent.obtain(now, now, MotionEvent.ACTION_DOWN, x, y, 0);
                    MotionEvent up = MotionEvent.obtain(now, now + 40, MotionEvent.ACTION_UP, x, y, 0);
                    webView.dispatchTouchEvent(down);
                    webView.dispatchTouchEvent(up);
                    down.recycle();
                    up.recycle();
                }
            });
        }
    }

    public void sendSwipe(final int dir) {
        if (webView != null) {
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    long now = SystemClock.uptimeMillis();
                    float cx = width * 0.5f;
                    float startY = height * 0.55f;
                    float endY = startY + (dir * 200f);
                    MotionEvent down = MotionEvent.obtain(now, now, MotionEvent.ACTION_DOWN, cx, startY, 0);
                    webView.dispatchTouchEvent(down);
                    down.recycle();
                    for (int i = 1; i <= 4; i++) {
                        float y = startY + (endY - startY) * (i / 4f);
                        MotionEvent move = MotionEvent.obtain(now, now + i * 15, MotionEvent.ACTION_MOVE, cx, y, 0);
                        webView.dispatchTouchEvent(move);
                        move.recycle();
                    }
                    MotionEvent up = MotionEvent.obtain(now, now + 75, MotionEvent.ACTION_UP, cx, endY, 0);
                    webView.dispatchTouchEvent(up);
                    up.recycle();
                }
            });
        }
    }

    public void destroy() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView != null) {
                    ViewGroup parent = (ViewGroup) webView.getParent();
                    if (parent != null) {
                        ViewGroup root = (ViewGroup) parent.getParent();
                        if (root != null) root.removeView(parent);
                    }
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
            }
        });
    }
}
