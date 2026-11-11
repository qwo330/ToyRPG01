Shader "ToyRPG/Actor Hit Flash Standard Cutout"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _Metallic ("Metallic", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0
        _HitFlashColor ("Hit Flash Color", Color) = (1,1,1,1)
        _HitFlashAmount ("Hit Flash Amount", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow finalcolor:ApplyFlash exclude_path:deferred
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _Cutoff;
        half _Metallic;
        half _Glossiness;
        fixed4 _HitFlashColor;
        half _HitFlashAmount;

        struct Input { float2 uv_MainTex; };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            clip(c.a - _Cutoff);
            o.Albedo = c.rgb;
            o.Alpha = c.a;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
        }

        void ApplyFlash(Input IN, SurfaceOutputStandard o, inout fixed4 color)
        {
            #ifdef UNITY_PASS_FORWARDADD
                color.rgb *= 1 - saturate(_HitFlashAmount);
            #else
                color.rgb = lerp(color.rgb, _HitFlashColor.rgb, saturate(_HitFlashAmount));
            #endif
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
}
