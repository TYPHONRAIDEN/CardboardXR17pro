package com.cardboardxr.browser;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Bitmap;
import android.graphics.Rect;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.util.DisplayMetrics;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.PixelCopy;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.FrameLayout;

import java.nio.ByteBuffer;

public class WebSurfaceBridge {
    private final Activity activity;
    private final int width;
    private final int height;
    private final Handler handler;
    private final Bitmap bitmap;
    private WebView webView;
    private Dialog dialog;
    private FrameLayout cinemaRoot;
    private WebView leftEyeWeb;
    private WebView rightEyeWeb;
    private boolean cinemaActive = false;
    private String currentUrl;
    private volatile byte[] latestBytes;
    private volatile boolean frameReady = false;
    private volatile boolean copyInFlight = false;

    public WebSurfaceBridge(Activity activity, int width, int height, final String initialUrl) {
        this.activity = activity;
        this.width = width;
        this.height = height;
        this.currentUrl = initialUrl;
        this.handler = new Handler(Looper.getMainLooper());
        this.bitmap = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    webView = new WebView(activity);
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

    private void configureWebView(WebView wv) {
        wv.setBackgroundColor(0xFF10141C);
        wv.setInitialScale(85);
        WebSettings settings = wv.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setDomStorageEnabled(true);
        settings.setMediaPlaybackRequiresUserGesture(false);
        settings.setUseWideViewPort(false);
        settings.setLoadWithOverviewMode(false);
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
            }
        });
    }
    public void toggleCinemaMode() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (cinemaActive) {
                    closeCinemaInternal();
                } else {
                    openCinemaInternal();
                }
            }
        });
    }

    private void openCinemaInternal() {
        if (cinemaActive) return;
        cinemaActive = true;
        String urlToPlay = (webView != null && webView.getUrl() != null) ? webView.getUrl() : currentUrl;

        DisplayMetrics dm = new DisplayMetrics();
        activity.getWindowManager().getDefaultDisplay().getRealMetrics(dm);
        int screenW = Math.max(dm.widthPixels, dm.heightPixels);
        int screenH = Math.min(dm.widthPixels, dm.heightPixels);

        int eyeW = screenW / 2;
        int paneW = (int) (eyeW * 0.72f);
        int paneH = (int) (paneW * 9f / 16f);
        int topMargin = (screenH - paneH) / 2;
        int leftMargin = (eyeW - paneW) / 2;

        cinemaRoot = new FrameLayout(activity);
        cinemaRoot.setBackgroundColor(0xCC000000);

        leftEyeWeb = new WebView(activity);
        configureWebView(leftEyeWeb);
        FrameLayout.LayoutParams lpLeft = new FrameLayout.LayoutParams(paneW, paneH);
        lpLeft.leftMargin = leftMargin;
        lpLeft.topMargin = topMargin;
        cinemaRoot.addView(leftEyeWeb, lpLeft);

        rightEyeWeb = new WebView(activity);
        configureWebView(rightEyeWeb);
        rightEyeWeb.getSettings().setMediaPlaybackRequiresUserGesture(false);
        FrameLayout.LayoutParams lpRight = new FrameLayout.LayoutParams(paneW, paneH);
        lpRight.leftMargin = eyeW + leftMargin;
        lpRight.topMargin = topMargin;
        cinemaRoot.addView(rightEyeWeb, lpRight);

        Button exitBtn = new Button(activity);
        exitBtn.setText("Exit Cinema");
        exitBtn.setTextColor(0xFFFFFFFF);
        exitBtn.setBackgroundColor(0xCC2563EB);
        FrameLayout.LayoutParams btnLp = new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.WRAP_CONTENT,
            ViewGroup.LayoutParams.WRAP_CONTENT,
            Gravity.TOP | Gravity.CENTER_HORIZONTAL
        );
        btnLp.topMargin = 24;
        exitBtn.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                closeCinemaInternal();
            }
        });
        cinemaRoot.addView(exitBtn, btnLp);

        activity.addContentView(cinemaRoot, new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.MATCH_PARENT
        ));

        leftEyeWeb.loadUrl(urlToPlay);
        rightEyeWeb.loadUrl(urlToPlay);
    }

    private void closeCinemaInternal() {
        cinemaActive = false;
        if (cinemaRoot != null) {
            ViewGroup parent = (ViewGroup) cinemaRoot.getParent();
            if (parent != null) parent.removeView(cinemaRoot);
            cinemaRoot = null;
        }
        if (leftEyeWeb != null) {
            leftEyeWeb.destroy();
            leftEyeWeb = null;
        }
        if (rightEyeWeb != null) {
            rightEyeWeb.destroy();
            rightEyeWeb = null;
        }
    }
    public void requestFrame() {
        if (cinemaActive || copyInFlight || dialog == null || webView == null) return;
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
        currentUrl = url;
        if (webView != null) {
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    webView.loadUrl(url);
                    if (leftEyeWeb != null) leftEyeWeb.loadUrl(url);
                    if (rightEyeWeb != null) rightEyeWeb.loadUrl(url);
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

    public String getCurrentUrl() {
        return currentUrl;
    }
    
    public void destroy() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    closeCinemaInternal();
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
