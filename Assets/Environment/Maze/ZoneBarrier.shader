Shader "Environment/Zone Barrier"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1.0, 0.5, 0.08, 1)
        _Intensity ("Intensity", Float) = 1.1
        _Fade ("Fade (set by script)", Range(0, 1)) = 1
        _Dashes ("Dashes across", Float) = 18
        _Rows ("Dash rows", Float) = 3
        _Speed ("Scroll speed", Float) = 0.35
        _Pulse ("Pulse", Range(0, 1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Field"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity, _Fade, _Dashes, _Rows, _Speed, _Pulse;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float phase : TEXCOORD1; float fogFactor : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                o.phase = centre.x * 1.7 + centre.z * 2.3;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float u = i.uv.x;
                float v = i.uv.y;
                float t = _Time.y;
                float cell = u * _Dashes;
                float bar = smoothstep(0.08, 0.3, 0.5 - abs(frac(cell) - 0.5));
                float seg = frac(v * _Rows - t * _Speed + floor(cell) * 0.37);
                float dash = smoothstep(0.0, 0.12, seg) * (1.0 - smoothstep(0.5, 0.62, seg));
                float side = smoothstep(0.0, 0.07, u) * (1.0 - smoothstep(0.93, 1.0, u));
                float height = 1.0 - smoothstep(0.75, 1.0, v);
                float foot = exp(-v * 10.0);
                float field = (0.12 + bar * dash * 0.75) * height + foot * 0.55;
                float pulse = 1.0 + _Pulse * sin(t * 2.2 + i.phase);
                float3 c = _Color.rgb * (field * side * _Intensity * _Fade * pulse);
                c = MixFogColor(c, float3(0, 0, 0), i.fogFactor);
                return half4(max(c, 0), 1);
            }
            ENDHLSL
        }
    }
}
