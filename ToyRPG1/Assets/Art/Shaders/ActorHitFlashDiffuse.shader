Shader "ToyRPG/Actor Hit Flash Diffuse"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _HitFlashColor ("Hit Flash Color", Color) = (1,1,1,1)
        _HitFlashAmount ("Hit Flash Amount", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert finalcolor:ApplyFlash exclude_path:deferred
        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _HitFlashColor;
        half _HitFlashAmount;

        struct Input { float2 uv_MainTex; };

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Alpha = c.a;
        }

        void ApplyFlash(Input IN, SurfaceOutput o, inout fixed4 color)
        {
            #ifdef UNITY_PASS_FORWARDADD
                color.rgb *= 1 - saturate(_HitFlashAmount);
            #else
                color.rgb = lerp(color.rgb, _HitFlashColor.rgb, saturate(_HitFlashAmount));
            #endif
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Diffuse"
}
