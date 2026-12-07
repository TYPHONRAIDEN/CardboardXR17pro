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

        Pass
        {
            GLSLPROGRAM
            #pragma only_renderers gles3

            #ifdef VERTEX
            out vec2 uv;
            void main()
            {
                uv = vec2(gl_MultiTexCoord0.x, 1.0 - gl_MultiTexCoord0.y);
                gl_Position = gl_ModelViewProjectionMatrix * gl_Vertex;
            }
            #endif

            #ifdef FRAGMENT
            #extension GL_OES_EGL_image_external : require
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
