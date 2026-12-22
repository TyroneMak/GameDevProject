Shader "Hidden/AlienNightSkyBake"
{
    Properties
    {
        _SkyColor ("Clear sky (between clouds)", Color) = (0.03, 0.045, 0.06, 1)
        _HazeColor ("Horizon haze", Color) = (0.13, 0.2, 0.2, 1)
        _GroundColor ("Below horizon", Color) = (0.03, 0.04, 0.08, 1)
        _CloudDark ("Cloud shadow", Color) = (0.07, 0.11, 0.12, 1)
        _CloudLit ("Cloud lit edge", Color) = (0.32, 0.48, 0.45, 1)
        _CloudPurple ("Cloud purple", Color) = (0.38, 0.3, 0.55, 1)
        _PurpleDir ("Purple side", Vector) = (0.7, 0.4, 0.6, 0)
        _LightDir ("Light (sun) direction", Vector) = (-0.6, 0.3, 0.7, 0)
        _Coverage ("Cloud coverage (lower = more cloud)", Range(0, 1)) = 0.45
        _Swirl ("Swirl", Range(0, 5)) = 2.6
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "AlienSkyCommon.cginc"

            float4 _SkyColor, _HazeColor, _GroundColor, _CloudDark, _CloudLit, _CloudPurple, _PurpleDir, _LightDir;
            float _Coverage, _Swirl;

            // Cloud density on the cloud deck at p (deck coordinates), with domain warping for the swirls.
            float Clouds(float2 p)
            {
                float wx; SKY_FBM2(wx, p * 0.55 + 1.7, 5)
                float wy; SKY_FBM2(wy, p * 0.55 + 9.2, 5)
                float n; SKY_FBM2(n, p + float2(wx, wy) * _Swirl, 6)
                return n;
            }

            float3 Sky(float3 d)
            {
                float h = d.y;
                float up = saturate(h);
                float3 col = lerp(_HazeColor.rgb, _SkyColor.rgb, pow(up, 0.45));

                // A cloud deck overhead: directions are projected onto it, so clouds bunch up towards the horizon.
                float2 p = d.xz / (up + 0.16) * 0.9;
                float2 toLight = normalize(_LightDir.xz + 1e-4) * 0.06;
                float n = Clouds(p);
                float nl = Clouds(p + toLight);
                float dens = smoothstep(_Coverage, _Coverage + 0.28, n);
                float lit = saturate((n - nl) * 6.0 + 0.45);                   // brighter on the side facing the light
                float fine; SKY_FBM2(fine, p * 6.0 + 4.0, 4)
                float3 cloud = lerp(_CloudDark.rgb, _CloudLit.rgb, lit * lit) * (0.7 + 0.6 * fine);

                // Purple on one side of the sky, with a ragged edge.
                float pv; SKY_FBM3(pv, d * 2.0 + 30.0, 4)
                float purple = smoothstep(0.15, 0.75, dot(d, normalize(_PurpleDir.xyz)) + (pv - 0.5) * 0.6);
                cloud = lerp(cloud, cloud * _CloudPurple.rgb / max(_CloudLit.rgb, 0.05) * 0.9, purple);

                // Thin cloud never quite clears near the horizon; it fades into haze.
                float horizon = exp(-up * 9.0);
                dens = lerp(dens, 0.55 + 0.3 * n, horizon * 0.8);
                col = lerp(col, cloud, dens);
                col += _HazeColor.rgb * horizon * 0.35;

                return lerp(col, _GroundColor.rgb, smoothstep(0.02, -0.12, h));
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float3 col = Sky(SkyLatLongToDir(i.uv));
                // Written as sRGB bytes into a linear target, with a little dither so dark gradients don't band.
                col = LinearToGammaSpace(max(col, 0.0));
                col += (SkyHash12(i.uv * 4096.0) - 0.5) / 255.0;
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
