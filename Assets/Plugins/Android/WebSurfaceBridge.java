package com.cardboardxr.browser;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Bitmap;
import android.graphics.Rect;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.view.MotionEvent;
import android.view.PixelCopy;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;

import java.nio.ByteBuffer;

public class WebSurfaceBridge {
    private final Activity activity;
    private final int width;
    private final int height;
    private final Handler handler;
    private final Bitmap bitmap;
    private WebView webView;
    private Dialog dialog;
    private volatile byte[] latestBytes;
    private volatile boolean frameReady = false;
    private volatile boolean copyInFlight = false;

    public WebSurfaceBridge(Activity activity, int width, int height, final String initialUrl) {
        this.activity = activity;
        this.width = width;
        this.height = height;
        this.handler = new Handler(Looper.getMainLooper());
        this.bitmap = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    webView = new WebView(activity);
                    webView.setBackgroundColor(0xFF10141C);
                    webView.setInitialScale(65);
                    WebSettings settings = webView.getSettings();
                    settings.setJavaScriptEnabled(true);
                    settings.setDomStorageEnabled(true);
                    settings.setMediaPlaybackRequiresUserGesture(false);
                    settings.setUseWideViewPort(true);
                    settings.setLoadWithOverviewMode(true);
                    webView.setWebViewClient(new WebViewClient());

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

                    dialog.setContentView(webView, new ViewGroup.LayoutParams(width, height));
                    dialog.show();
                    if (dlgWin != null) {
                        dlgWin.setLayout(width, height);
                    }
                    webView.loadUrl(initialUrl);
                } catch (Exception ignored) {
                }
            }
        });
    }

    public void requestFrame() {
        if (copyInFlight || dialog == null || webView == null) return;
        copyInFlight = true;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    Window dlgWin = dialog.getWindow();
                    if (dlgWin == null) {
                        copyInFlight = false;
                        return;
                    }
                    Rect srcRect = new Rect(0, 0, width, height);
                    PixelCopy.request(dlgWin, srcRect, bitmap, new PixelCopy.OnPixelCopyFinishedListener() {
                        @Override
                        public void onPixelCopyFinished(int copyResult) {
                            try {
                                if (copyResult == PixelCopy.SUCCESS) {
                                    ByteBuffer buf = ByteBuffer.allocate(width * height * 4);
                                    bitmap.copyPixelsToBuffer(buf);
                                    latestBytes = buf.array();
                                    frameReady = true;
                                }
                            } catch (Exception ignored) {
                            } finally {
                                copyInFlight = false;
                            }
                        }
                    }, handler);
                } catch (Exception ignored) {
                    copyInFlight = false;
                }
            }
        });
    }

    public boolean hasNewFrame() {
        return frameReady;
    }

    public byte[] consumeFrame() {
        frameReady = false;
        return latestBytes;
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
                try {
                    if (dialog != null) {
                        dialog.dismiss();
                        dialog = null;
                    }
                    if (webView != null) {
                        webView.destroy();
                        webView = null;
                    }
                } catch (Exception ignored) {
                }
            }
        });
    }
}
