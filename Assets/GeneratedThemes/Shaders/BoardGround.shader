Shader "GeneratedThemes/BoardGround"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite Texture", 2D) = "white" {}
        _GroundTex("Earth grain", 2D) = "white" {}
        _EarthColor("Earth color", Color) = (0.57,0.38,0.20,1)
        _GrainStrength("Grain strength", Range(0,1)) = 0.28
        _GridOpacity("Cell crease strength", Range(0,0.5)) = 0.13
        _JointWidth("Joint width", Range(0.002,0.05)) = 0.009
        _CornerRadius("Joint corner radius", Range(0.01,0.15)) = 0.055
        _BevelWidth("Earth edge width", Range(0.01,0.1)) = 0.065
        _BevelStrength("Earth edge relief", Range(0,1)) = 0.85
        _GridCount("Columns and rows", Vector) = (8,9,0,0)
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
            TEXTURE2D(_GroundTex);
            SAMPLER(sampler_GroundTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _EarthColor, _GridCount;
                float _GrainStrength, _GridOpacity;
                float _JointWidth, _CornerRadius, _BevelWidth, _BevelStrength;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.positionOS.xy + 0.5;
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                float2 grainUV = lerp(0.05,0.95,frac(v.uv * _GridCount.xy));
                float3 grain = SAMPLE_TEXTURE2D(_GroundTex,sampler_GroundTex,grainUV).rgb;
                float intensity = dot(grain,float3(0.2126,0.7152,0.0722));
                float variation = clamp((intensity-0.30)*_GrainStrength*2,-0.25,0.25);
                float2 cellUV = frac(v.uv * _GridCount.xy);
                // Rounded earth slabs share a recessed joint. The lip catches light
                // from the upper left, including at four-way intersections.
                float2 position = cellUV - 0.5;
                float2 corner = abs(position) - (0.5 - _JointWidth - _CornerRadius);
                float distance = length(max(corner,0)) + min(max(corner.x,corner.y),0) - _CornerRadius;
                float antialias = max(fwidth(distance),0.0005);
                float slab = 1 - smoothstep(-antialias*0.5,antialias*0.5,distance);
                float2 normal = corner.x > corner.y ? float2(sign(position.x),0) : float2(0,sign(position.y));
                if (corner.x > 0 && corner.y > 0)
                    normal = normalize(max(corner,0) * sign(position));
                float lighting = dot(normal,normalize(float2(-0.6,0.8)));
                float lip = 1 - smoothstep(0,_BevelWidth,max(-distance,0));
                float3 earth = _EarthColor.rgb * (1+variation);
                float3 edgeColor = earth * (1 + lighting * _BevelStrength);
                float3 slabColor = lerp(earth,edgeColor,lip);
                float3 jointColor = earth * (0.50 - _GridOpacity*0.35);
                float3 color = lerp(jointColor,slabColor,slab);
                return half4(color,_EarthColor.a);
            }
            ENDHLSL
        }
    }
}

