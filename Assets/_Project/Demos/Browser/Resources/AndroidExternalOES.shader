Shader "Unlit/AndroidExternalOES"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Transparent" }
        LOD 100
        Cull Off
        ZWrite Off

        Pass
        {
            GLSLPROGRAM
            #pragma only_renderers gles3

            #ifdef VERTEX
            in vec4 in_POSITION0;
            in vec2 in_TEXCOORD0;
            out vec2 uv;
            uniform mat4 unity_ObjectToWorld;
            uniform mat4 unity_MatrixVP;
            void main()
            {
                uv = vec2(in_TEXCOORD0.x, 1.0 - in_TEXCOORD0.y);
                gl_Position = unity_MatrixVP * (unity_ObjectToWorld * in_POSITION0);
            }
            #endif

            #ifdef FRAGMENT
            #extension GL_OES_EGL_image_external_essl3 : require
            uniform samplerExternalOES _MainTex;
            in vec2 uv;
            out vec4 fragColor;
            void main()
            {
                fragColor = texture(_MainTex, uv);
            }
            #endif
            ENDGLSL
        }
    }
}
