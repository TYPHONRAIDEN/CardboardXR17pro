package com.cardboardxr.browser;

import android.app.Activity;
import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.media.AudioManager;
import android.os.SystemClock;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.webkit.WebChromeClient;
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
    private WebView webView;
    private Bitmap bitmap;
    private Canvas bitmapCanvas;
    private volatile byte[] latestFrame;
    private volatile boolean hasFrame = false;
    private volatile String currentUrl;
    private FrameLayout overlayContainer;
    private boolean overlayOpen = false;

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
                    webView.setInitialScale(65);

                    WebSettings settings = webView.getSettings();
                    settings.setJavaScriptEnabled(true);
                    settings.setDomStorageEnabled(true);
                    settings.setMediaPlaybackRequiresUserGesture(false);
                    settings.setUseWideViewPort(true);
                    settings.setLoadWithOverviewMode(true);
                    settings.setSupportZoom(false);
                    settings.setBuiltInZoomControls(false);

                    webView.setWebViewClient(new WebViewClient() {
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
        public void toggleVideoOverlay() {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView == null) return;
                ViewGroup decor = (ViewGroup) activity.getWindow().getDecorView();
                if (!overlayOpen) {
                    overlayContainer = new FrameLayout(activity);
                    overlayContainer.setBackgroundColor(0xE6080A0F);

                    if (webView.getParent() instanceof ViewGroup) {
                        ((ViewGroup) webView.getParent()).removeView(webView);
                    }
                    FrameLayout.LayoutParams webParams = new FrameLayout.LayoutParams(
                        ViewGroup.LayoutParams.MATCH_PARENT,
                        ViewGroup.LayoutParams.MATCH_PARENT
                    );
                    webParams.setMargins(24, 68, 24, 24);
                    overlayContainer.addView(webView, webParams);

                    Button closeBtn = new Button(activity);
                    closeBtn.setText("Back to 3D VR");
                    closeBtn.setTextColor(0xFFFFFFFF);
                    closeBtn.setBackgroundColor(0xFF2563EB);
                    closeBtn.setOnClickListener(new View.OnClickListener() {
                        @Override
                        public void onClick(View v) {
                            toggleVideoOverlay();
                        }
                    });
                    FrameLayout.LayoutParams btnParams = new FrameLayout.LayoutParams(
                        ViewGroup.LayoutParams.WRAP_CONTENT,
                        ViewGroup.LayoutParams.WRAP_CONTENT
                    );
                    btnParams.gravity = Gravity.TOP | Gravity.END;
                    btnParams.setMargins(0, 10, 24, 0);
                    overlayContainer.addView(closeBtn, btnParams);

                    decor.addView(overlayContainer, new ViewGroup.LayoutParams(
                        ViewGroup.LayoutParams.MATCH_PARENT,
                        ViewGroup.LayoutParams.MATCH_PARENT
                    ));
                    webView.onResume();
                    overlayOpen = true;
                } else {
                    if (overlayContainer != null) {
                        overlayContainer.removeView(webView);
                        decor.removeView(overlayContainer);
                        overlayContainer = null;
                    }
                    int wSpec = View.MeasureSpec.makeMeasureSpec(width, View.MeasureSpec.EXACTLY);
                    int hSpec = View.MeasureSpec.makeMeasureSpec(height, View.MeasureSpec.EXACTLY);
                    webView.measure(wSpec, hSpec);
                    webView.layout(0, 0, width, height);
                    overlayOpen = false;
                }
            }
        });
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
                float cx = Math.max(0f, Math.min(width - 1f, normX * width));
                float cy = Math.max(0f, Math.min(height - 1f, normY * height));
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

    private volatile String extractedVideoUrl = "";

    public void queryActiveVideoStream() {
        extractedVideoUrl = "";
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (webView == null) return;
                webView.evaluateJavascript(
                    "(function(){var v=document.querySelector('video');if(!v)return '';var u=v.currentSrc||v.src||'';if(u&&!u.startsWith('blob:')){v.pause();return u;}return '';})()",
                    new android.webkit.ValueCallback<String>() {
                        @Override
                        public void onReceiveValue(String value) {
                            if (value != null && value.length() > 2) {
                                extractedVideoUrl = value.replace("\"", "");
                            }
                        }
                    }
                );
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
                    if (overlayContainer != null) {
                        ViewGroup decor = (ViewGroup) activity.getWindow().getDecorView();
                        overlayContainer.removeView(webView);
                        decor.removeView(overlayContainer);
                        overlayContainer = null;
                    }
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
