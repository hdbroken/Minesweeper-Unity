Shader "GeneratedThemes/RevealedDepth"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
        _ShadowColor("Inset shadow", Color) = (0.12,0.06,0.02,0.72)
        _HighlightColor("Lit wall edge", Color) = (1,0.88,0.65,0.22)
        _Width("Recess shadow width", Range(0.02,0.3)) = 0.16
        _SeamAlpha("Floor seam", Range(0,0.3)) = 0.07
        _Edges("Covered neighbors: left right top bottom", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            CBUFFER_START(UnityPerMaterial)
                float4 _ShadowColor, _HighlightColor, _Edges;
                float _Width, _SeamAlpha;
            CBUFFER_END
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                float2 uv = v.uv;
                float left = pow(saturate(1 - uv.x / _Width), 2) * _Edges.x;
                float right = pow(saturate(1 - (1 - uv.x) / (_Width * 0.55)), 2) * _Edges.y;
                float top = pow(saturate(1 - (1 - uv.y) / _Width), 2) * _Edges.z;
                float bottom = pow(saturate(1 - uv.y / (_Width * 0.55)), 2) * _Edges.w;
                float wall = max((1 - smoothstep(0,0.035,uv.x)) * _Edges.x,
                    (1 - smoothstep(0,0.035,1-uv.y)) * _Edges.z);
                float shadow = saturate(max(left * 0.9, top) + max(right,bottom) * 0.3 + wall * 0.32);
                float edgeDistance = min(min(uv.x,1-uv.x),min(uv.y,1-uv.y));
                float seam = (1 - smoothstep(0,0.012,edgeDistance)) * _SeamAlpha;
                float highlight = max((1-smoothstep(0,0.018,1-uv.x))*_Edges.y,
                    (1-smoothstep(0,0.018,uv.y))*_Edges.w) * _HighlightColor.a;
                float darkAlpha = max(shadow * _ShadowColor.a, seam);
                float alpha = saturate(darkAlpha + highlight);
                float3 color = lerp(_ShadowColor.rgb, _HighlightColor.rgb, highlight / max(alpha,0.001));
                return half4(color,alpha * v.color.a);
            }
            ENDHLSL
        }
    }
}
