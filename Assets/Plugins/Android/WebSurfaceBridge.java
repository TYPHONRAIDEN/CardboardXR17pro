package com.cardboardxr.browser;

import android.app.Activity;
import android.app.Dialog;
import android.content.Context;
import android.graphics.Canvas;
import android.graphics.SurfaceTexture;
import android.media.AudioManager;
import android.opengl.GLES11Ext;
import android.opengl.GLES20;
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

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.FloatBuffer;

public class WebSurfaceBridge {
    private final Activity activity;
    private final int width;
    private final int height;
    private final int unityTexId;
    private Dialog dialog;
    private SurfaceWebView webView;
    private SurfaceTexture surfaceTexture;
    private Surface surface;
    private volatile boolean frameAvailable = false;
    private volatile String currentUrl;

    private int oesTexId = 0;
    private int fboId = 0;
    private int glProgram = 0;
    private FloatBuffer quadBuffer;
    private boolean glReady = false;

    private static final String VS_SRC =
        "attribute vec2 aPos;\n" +
        "attribute vec2 aUv;\n" +
        "varying vec2 vUv;\n" +
        "void main() {\n" +
        "  vUv = aUv;\n" +
        "  gl_Position = vec4(aPos, 0.0, 1.0);\n" +
        "}\n";

    private static final String FS_SRC =
        "#extension GL_OES_EGL_image_external : require\n" +
        "precision mediump float;\n" +
        "uniform samplerExternalOES uTex;\n" +
        "varying vec2 vUv;\n" +
        "void main() {\n" +
        "  gl_FragColor = texture2D(uTex, vUv);\n" +
        "}\n";

    private class SurfaceWebView extends WebView {
        public SurfaceWebView(Context context) {
            super(context);
        }

        @Override
        protected void onDraw(Canvas canvas) {
            if (surface != null && surface.isValid()) {
                try {
                    Canvas sc = surface.lockHardwareCanvas();
                    if (sc != null) {
                        sc.save();
                        sc.scale(
                            (float) width / Math.max(1, getWidth()),
                            (float) height / Math.max(1, getHeight())
                        );
                        super.onDraw(sc);
                        sc.restore();
                        surface.unlockCanvasAndPost(sc);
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
        this.unityTexId = unityTexId;
        this.currentUrl = initialUrl;

        initGlOnUnityThread();

        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    AudioManager am = (AudioManager) activity.getSystemService(Context.AUDIO_SERVICE);
                    if (am != null) {
                        am.requestAudioFocus(null, AudioManager.STREAM_MUSIC, AudioManager.AUDIOFOCUS_GAIN);
                    }

                    surfaceTexture = new SurfaceTexture(oesTexId);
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
    private void initGlOnUnityThread() {
        int[] tex = new int[1];
        GLES20.glGenTextures(1, tex, 0);
        oesTexId = tex[0];
        GLES20.glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, oesTexId);
        GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_MIN_FILTER, GLES20.GL_LINEAR);
        GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_MAG_FILTER, GLES20.GL_LINEAR);
        GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_WRAP_S, GLES20.GL_CLAMP_TO_EDGE);
        GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_WRAP_T, GLES20.GL_CLAMP_TO_EDGE);

        int[] fbo = new int[1];
        GLES20.glGenFramebuffers(1, fbo, 0);
        fboId = fbo[0];

        int vs = compileShader(GLES20.GL_VERTEX_SHADER, VS_SRC);
        int fs = compileShader(GLES20.GL_FRAGMENT_SHADER, FS_SRC);
        glProgram = GLES20.glCreateProgram();
        GLES20.glAttachShader(glProgram, vs);
        GLES20.glAttachShader(glProgram, fs);
        GLES20.glLinkProgram(glProgram);

        float[] quad = {
            -1f, -1f, 0f, 1f,
             1f, -1f, 1f, 1f,
            -1f,  1f, 0f, 0f,
             1f,  1f, 1f, 0f
        };
        quadBuffer = ByteBuffer.allocateDirect(quad.length * 4).order(ByteOrder.nativeOrder()).asFloatBuffer();
        quadBuffer.put(quad).position(0);
        glReady = true;
    }

    private static int compileShader(int type, String src) {
        int s = GLES20.glCreateShader(type);
        GLES20.glShaderSource(s, src);
        GLES20.glCompileShader(s);
        return s;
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
        if (!glReady || surfaceTexture == null) return false;

        if (frameAvailable) {
            frameAvailable = false;
            try {
                surfaceTexture.updateTexImage();

                int[] prevFbo = new int[1];
                int[] prevVp = new int[4];
                int[] prevProg = new int[1];
                GLES20.glGetIntegerv(GLES20.GL_FRAMEBUFFER_BINDING, prevFbo, 0);
                GLES20.glGetIntegerv(GLES20.GL_VIEWPORT, prevVp, 0);
                GLES20.glGetIntegerv(GLES20.GL_CURRENT_PROGRAM, prevProg, 0);

                GLES20.glBindFramebuffer(GLES20.GL_FRAMEBUFFER, fboId);
                GLES20.glFramebufferTexture2D(
                    GLES20.GL_FRAMEBUFFER,
                    GLES20.GL_COLOR_ATTACHMENT0,
                    GLES20.GL_TEXTURE_2D,
                    unityTexId,
                    0
                );

                GLES20.glViewport(0, 0, width, height);
                GLES20.glDisable(GLES20.GL_DEPTH_TEST);
                GLES20.glDisable(GLES20.GL_CULL_FACE);
                GLES20.glUseProgram(glProgram);

                GLES20.glActiveTexture(GLES20.GL_TEXTURE0);
                GLES20.glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, oesTexId);
                int uTexLoc = GLES20.glGetUniformLocation(glProgram, "uTex");
                GLES20.glUniform1i(uTexLoc, 0);

                int aPos = GLES20.glGetAttribLocation(glProgram, "aPos");
                int aUv = GLES20.glGetAttribLocation(glProgram, "aUv");
                quadBuffer.position(0);
                GLES20.glEnableVertexAttribArray(aPos);
                GLES20.glVertexAttribPointer(aPos, 2, GLES20.GL_FLOAT, false, 16, quadBuffer);
                quadBuffer.position(2);
                GLES20.glEnableVertexAttribArray(aUv);
                GLES20.glVertexAttribPointer(aUv, 2, GLES20.GL_FLOAT, false, 16, quadBuffer);

                GLES20.glDrawArrays(GLES20.GL_TRIANGLE_STRIP, 0, 4);

                GLES20.glDisableVertexAttribArray(aPos);
                GLES20.glDisableVertexAttribArray(aUv);
                GLES20.glBindFramebuffer(GLES20.GL_FRAMEBUFFER, prevFbo[0]);
                GLES20.glViewport(prevVp[0], prevVp[1], prevVp[2], prevVp[3]);
                GLES20.glUseProgram(prevProg[0]);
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
