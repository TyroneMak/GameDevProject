Shader "Environment/Red Haze Glow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.9, 0.06, 0.12, 1)
        _Intensity ("Intensity", Float) = 0.35
        _Side ("Side softness", Range(0.2, 4)) = 1.2
        _Up ("Height falloff", Range(0.2, 6)) = 2.2
        _Fade ("Fade (set by script)", Range(0, 1)) = 1
        _Round ("Round (1 = a ball of haze)", Range(0, 1)) = 0
        _Spread ("Spread (how far past its size the glow reaches)", Range(1, 3)) = 1.02
        _GroundY ("Ground height (world Y)", Float) = 0.937
        _GroundSoft ("Fade into the ground", Float) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Intensity, _Side, _Up, _Fade, _Round, _Spread, _GroundY, _GroundSoft;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float near : TEXCOORD1; float posY : TEXCOORD2; };

            // The quad always turns to face the camera around the vertical axis, so a haze patch looks the same from any side.
            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float3 toCam = _WorldSpaceCameraPos - centre;
                toCam.y = 0;
                toCam = toCam / max(length(toCam), 0.0001);
                float3 right = float3(toCam.z, 0, -toCam.x);
                float sx = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float sy = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                // a ball turns fully to the camera, so it stays round when seen from above too
                float3 up = float3(0, 1, 0);
                if (_Round > 0.5) { right = UNITY_MATRIX_V[0].xyz; up = UNITY_MATRIX_V[1].xyz; }
                // drawn bigger than built so the glow can fade out slowly past its old edge: balls grow from the middle, wall glows upwards from the ground
                float spread = max(_Spread, 1.0);
                float qx = input.positionOS.x * spread;
                float qy = _Round > 0.5 ? input.positionOS.y * spread : (input.positionOS.y + 0.5) * spread - 0.5;
                float3 posWS = centre + right * (qx * sx) + up * (qy * sy);
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = input.uv;
                o.posY = posWS.y;
                // fades out close to the camera, so walking through a patch doesn't fill the screen with red
                o.near = smoothstep(0.5, 2.0, distance(_WorldSpaceCameraPos, centre));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Falls off like light in fog: bright near the source with a long soft tail, instead of a flat sheet with an edge.
                // q and v are measured in the patch's built size (1 = its old edge).
                float spread = max(_Spread, 1.0);
                float2 q = (i.uv * 2.0 - 1.0) * spread;
                float v = i.uv.y * spread;
                float side = pow(1.0 / (1.0 + q.x * q.x / 0.072), _Side * 0.7);
                float up = pow(1.0 / (1.0 + v * v / 0.0288), _Up * 0.45);
                float rim = smoothstep(1.0, 0.6, max(abs(i.uv.x * 2.0 - 1.0), i.uv.y));
                float wallGlow = side * up * rim;
                // a ball: a glowing middle that spreads out softly, like the halo round a lamp
                float r = length(q);
                float ball = smoothstep(spread, 0.55 * spread, r) / (1.0 + r * r / 0.072);
                // fades out just above the ground, so there's no hard line where the patch meets it
                float ground = smoothstep(_GroundY, _GroundY + _GroundSoft, i.posY);
                float g = lerp(wallGlow, ball, _Round) * _Intensity * _Fade * i.near * ground;
                // a little noise keeps the dark gradient from banding in 8 bit
                float n = frac(sin(dot(i.positionCS.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                half3 c = _Color.rgb * g * (1.0 + n * 0.08);
                return half4(max(c, 0), 1);
            }
            ENDHLSL
        }
    }
}
