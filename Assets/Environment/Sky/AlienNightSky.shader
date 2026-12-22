Shader "Skybox/Alien Night Sky"
{
    Properties
    {
        _Exposure ("Exposure", Range(0, 4)) = 1
        [NoScaleOffset] _NebulaTex ("Clouds (baked, lat-long)", 2D) = "black" {}
        _GroundColor ("Below horizon", Color) = (0.03, 0.04, 0.08, 1)

        [Header(Day)]
        _Day ("Daylight (NightProgression sets this in Play mode)", Range(0, 1)) = 0
        [NoScaleOffset] _DayTex ("Clouds by day (baked, lat-long)", 2D) = "grey" {}
        _DayGroundColor ("Below horizon by day", Color) = (0.25, 0.3, 0.33, 1)
        _SunDir ("Direction of the sun by day", Vector) = (0, 0.6, -0.8, 0)
        _SunColor ("Sun colour", Color) = (1, 0.95, 0.85, 1)
        _SunSize ("Sun radius (degrees)", Range(0.2, 5)) = 1.4
        _DawnColor ("Dawn and dusk glow", Color) = (1, 0.5, 0.32, 1)

        [Header(Stars)]
        _StarBrightness ("Brightness", Range(0, 4)) = 1.2
        _StarDensity ("Density", Range(0, 3)) = 1
        _ClearSky ("Cloud brightness that still shows stars", Range(0.001, 0.2)) = 0.03

        [Header(Lightning)]
        _BoltColor ("Bolt colour", Color) = (0.85, 0.8, 1, 1)
        _BoltGlow ("Glow colour", Color) = (0.6, 0.4, 1, 1)
        _BoltDir ("Direction (xz)", Vector) = (0.8, 0, 0.6, 0)
        _BoltWidth ("Half width of the storm (degrees)", Range(5, 180)) = 40
        _BoltRate ("Strikes (higher = more often)", Range(0, 3)) = 1
        [Toggle] _ForceBolt ("Test: keep a bolt on screen", Float) = 0

        [Header(Aurora)]
        _AuroraColorA ("Lower colour", Color) = (0.3, 0.95, 0.6, 1)
        _AuroraColorB ("Upper colour", Color) = (0.5, 0.3, 0.9, 1)
        _AuroraStrength ("Strength", Range(0, 3)) = 0.5
        _AuroraDir ("Direction (xz)", Vector) = (0.85, 0, 0.5, 0)
        _AuroraWidth ("Half width (degrees)", Range(5, 180)) = 30
        _AuroraSpeed ("Speed", Range(0, 4)) = 1

        [Header(Planet)]
        _LightDir ("Direction of the sun", Vector) = (-0.5, 0.3, -0.8, 0)
        _PlanetDir ("Direction", Vector) = (-0.43, 0.41, 0.81, 0)
        _PlanetRadius ("Radius (degrees)", Range(0.5, 30)) = 8
        _PlanetColorA ("Rock", Color) = (0.62, 0.63, 0.62, 1)
        _PlanetColorB ("Dark rock", Color) = (0.36, 0.37, 0.38, 1)
        _BreakDir ("Side that is breaking up", Vector) = (0.7, -0.4, -0.5, 0)
        _CoreGlow ("Glow inside the cracks", Color) = (0.35, 0.9, 0.8, 1)
        _RingNormal ("Ring axis", Vector) = (0, 1, 0, 0)
        _RingInner ("Ring inner (planet radii)", Float) = 1.35
        _RingOuter ("Ring outer (planet radii)", Float) = 2.3
        _RingColor ("Ring colour", Color) = (0.62, 0.62, 0.6, 1)
        _Veil ("Cloud in front of the planet", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "AlienSkyCommon.cginc"

            sampler2D _NebulaTex, _DayTex;
            float _Day, _SunSize;
            float4 _DayGroundColor, _SunDir, _SunColor, _DawnColor;
            float _Exposure, _StarBrightness, _StarDensity, _ClearSky;
            float _BoltWidth, _BoltRate, _ForceBolt;
            float _AuroraStrength, _AuroraWidth, _AuroraSpeed;
            float _PlanetRadius, _RingInner, _RingOuter, _Veil;
            float4 _GroundColor, _BoltColor, _BoltGlow, _AuroraColorA, _AuroraColorB;
            float4 _PlanetColorA, _PlanetColorB, _CoreGlow, _RingColor;
            float4 _BoltDir, _AuroraDir, _LightDir, _PlanetDir, _BreakDir, _RingNormal;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float WrapAngle(float a) { return a - 2.0 * SKY_PI * floor((a + SKY_PI) / (2.0 * SKY_PI)); }

            // ---------------------------------------------------------------- stars
            // One layer of stars: at most one star per cell of a 3D grid laid over the sky.
            float3 Stars(float3 d, float pxA, float scale, float density, float size, float halo, float twinkle)
            {
                float3 p = d * scale;
                float3 cell = floor(p);
                float3 h = SkyHash33(cell);
                if (h.x > density) return 0;
                float px = pxA * scale;                              // one screen pixel, in cell units
                float3 offs = (SkyHash33(cell + 19.7) - 0.5) * 0.6;
                float dist = length(p - cell - 0.5 - offs);
                float mag = h.y * h.y * h.y;                         // many faint stars, a few bright ones
                float sigma = max(size * (0.4 + mag), px * 0.55);
                float b = (0.25 + 1.6 * mag) * exp(-dist * dist / (sigma * sigma));
                b += halo * mag * exp(-dist * dist / (0.0035 + 0.006 * mag));
                b *= 1.0 + twinkle * sin(_Time.y * (1.5 + 3.0 * h.z) + h.y * 40.0);
                return lerp(float3(0.70, 0.80, 1.00), float3(1.00, 0.86, 0.72), h.z) * b;
            }

            // ---------------------------------------------------------------- lightning
            // Horizontal offset of a bolt (radians) at s = 0 (cloud base) .. 1 (horizon): jagged, more so further down.
            float BoltPath(float s, float seed)
            {
                float j = 0.0, amp = 0.05, f = 6.0;
                [unroll] for (int o = 0; o < 4; o++) { j += (SkyNoise2(float2(s * f, seed)) - 0.5) * amp; amp *= 0.5; f *= 2.3; }
                return j;
            }

            // Adds the bolts; 'flash' returns how much the clouds near a bolt light up.
            float3 Lightning(float3 d, float pxA, float t, out float flash)
            {
                flash = 0.0;
                float3 col = 0;
                float az = atan2(d.x, d.z);
                float el = asin(clamp(d.y, -1.0, 1.0));
                float centre = atan2(_BoltDir.x, _BoltDir.z);
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float period = (5.5 + 2.7 * k) / max(_BoltRate, 0.05);
                    float tt = t + 1.9 * k;
                    float cycle = floor(tt / period);
                    float age = tt - cycle * period;                 // seconds since this slot's strike
                    if (_ForceBolt > 0.5 && k == 0) { cycle = 4.0; age = 0.02; }
                    float3 h = SkyHash33(float3(cycle, k * 7.0, 3.1));
                    if ((h.z < 0.3 && _ForceBolt < 0.5) || age > 0.45) continue;   // some slots stay quiet
                    // a strike: bright, flickering, then gone
                    float life = saturate(1.0 - age / 0.45);
                    float flick = (frac(age * 13.0 + h.x * 5.0) < 0.55 ? 1.0 : 0.35) * life;
                    float az0 = centre + (h.x - 0.5) * 2.0 * radians(_BoltWidth);
                    float top = radians(18.0 + 14.0 * h.y);
                    float dx = WrapAngle(az - az0) * cos(el);
                    float glowDist = length(float2(dx, (el - top) * 0.7));
                    flash += flick * exp(-glowDist / 0.18);
                    if (el > top + 0.01 || el < -0.02 || abs(dx) > 0.25) continue;
                    float s = saturate((top - el) / top);
                    float seed = cycle * 13.7 + k * 31.0;
                    float w = max(0.0010, pxA * 0.7);
                    float dist = abs(dx - BoltPath(s, seed));
                    float bolt = exp(-dist * dist / (w * w)) + 0.25 * exp(-dist / 0.012);
                    // one branch, splitting off part of the way down
                    float s0 = 0.25 + 0.3 * h.y;
                    if (s > s0)
                    {
                        float side = h.x > 0.5 ? 1.0 : -1.0;
                        float bx = BoltPath(s0, seed) + side * (s - s0) * 0.22 + BoltPath(s, seed + 5.0) * 0.6;
                        float bd = abs(dx - bx);
                        float fade = saturate(1.0 - (s - s0) / 0.45);
                        bolt += fade * (0.7 * exp(-bd * bd / (w * w * 0.6)) + 0.15 * exp(-bd / 0.01));
                    }
                    bolt *= smoothstep(top + 0.01, top - 0.02, el);   // starts inside the cloud
                    col += (_BoltColor.rgb * 2.0 + _BoltGlow.rgb) * bolt * flick;
                }
                return col;
            }

            // ---------------------------------------------------------------- shooting stars
            float3 Meteors(float3 d, float pxA, float t)
            {
                float3 col = 0;
                float az = atan2(d.x, d.z);
                float el = asin(clamp(d.y, -1.0, 1.0));
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float period = 7.0 + 4.0 * k;
                    float tt = t + 3.3 * k;
                    float cycle = floor(tt / period);
                    float age = tt - cycle * period;
                    float3 h = SkyHash33(float3(cycle, k * 5.0, 9.4));
                    if (h.z < 0.45 || age > 0.9) continue;
                    float2 start = float2((h.x - 0.5) * 2.4, radians(25.0 + 35.0 * h.y));
                    float2 vel = normalize(float2(h.y - 0.5, -0.6)) * 0.35;      // radians per second, falling
                    float2 head = start + vel * age;
                    float2 rel = float2(WrapAngle(az - head.x) * cos(el), el - head.y);
                    float2 dir = normalize(vel);
                    float along = dot(rel, -dir);                     // distance back along the tail
                    float across = abs(rel.x * dir.y - rel.y * dir.x);
                    float tail = 0.09 * saturate(age * 4.0);
                    float w = max(0.0008, pxA * 0.6);
                    float m = exp(-across * across / (w * w)) * smoothstep(tail, 0.0, along) * step(-0.002, along);
                    col += float3(0.8, 0.95, 1.0) * m * 1.5 * saturate(1.0 - age / 0.9);
                }
                return col;
            }

            // ---------------------------------------------------------------- aurora
            float3 Aurora(float3 d, float t)
            {
                if (d.y < -0.02 || d.y > 0.5) return 0;
                float2 hz = normalize(d.xz + 1e-5);
                float facing = dot(hz, normalize(_AuroraDir.xz));
                float mask = smoothstep(cos(radians(_AuroraWidth)), cos(radians(_AuroraWidth * 0.35)), facing);
                if (mask <= 0.0) return 0;
                float x = atan2(d.x, d.z) * 3.0;
                float el = asin(d.y);
                float fold = x + 0.5 * sin(x * 1.3 + t * 0.06) + 0.4 * SkyNoise2(float2(x * 1.5, t * 0.04));
                float base = 0.03 + 0.05 * SkyNoise2(float2(fold * 0.7, t * 0.02));
                float rays = SkyNoise2(float2(fold * 9.0, t * 0.12));
                rays = 0.5 + 0.5 * rays + 0.3 * SkyNoise2(float2(fold * 27.0, t * 0.2));
                float sheet = smoothstep(0.2, 0.7, SkyNoise2(float2(fold * 0.9 + 3.0, t * 0.03)));
                float above = el - base;
                float a = max(above, 0.0);
                float3 col = _AuroraColorA.rgb * exp(-a * 10.0)
                           + _AuroraColorB.rgb * 0.4 * exp(-a * 4.0) * smoothstep(0.02, 0.12, a);
                return col * smoothstep(-0.01, 0.02, above) * sheet * rays * mask * smoothstep(0.5, 0.3, d.y) * _AuroraStrength;
            }

            // ---------------------------------------------------------------- planet
            // Ray (from the viewer, along d) against a sphere of angular radius R at distance 1 in direction c.
            // Returns anti-aliased coverage, and the hit distance and normal.
            float Sphere(float3 d, float pxA, float3 c, float R, out float t, out float3 n)
            {
                float r = sin(R);
                float b = dot(d, c);
                float disc = b * b - (1.0 - r * r);
                t = b - sqrt(max(disc, 0.0));
                n = disc > 0.0 ? normalize(d * t - c) : normalize(d - c * b);
                float chord = length(d - c);
                return saturate((2.0 * sin(R * 0.5) - chord) / max(pxA, 1e-6) + 0.5);
            }

            float RingDensity(float rr)
            {
                float x = (rr - _RingInner) / (_RingOuter - _RingInner);
                if (x <= 0.0 || x >= 1.0) return 0;
                float dens = 0.35 + 0.45 * SkyNoise2(float2(rr * 30.0, 0.5)) + 0.25 * SkyNoise2(float2(rr * 90.0, 2.5));
                dens *= smoothstep(0.0, 0.05, abs(x - 0.6));               // a gap
                dens *= smoothstep(0.0, 0.05, x) * smoothstep(1.0, 0.9, x);
                return saturate(dens * (0.9 - 0.4 * x));
            }

            float3 Planet(float3 d, float pxA, float3 col, float cloud, float3 sky)
            {
                float3 P = normalize(_PlanetDir.xyz);
                float R = radians(_PlanetRadius);
                if (dot(d, P) < cos(R * 3.6)) return col;           // nothing out here

                float3 L = normalize(_LightDir.xyz);
                float3 A = normalize(_RingNormal.xyz);
                float3 B = normalize(_BreakDir.xyz);
                float r = sin(R);

                float tp; float3 N;
                float cover = Sphere(d, pxA, P, R, tp, N);

                float3 planetCol = 0;
                if (cover > 0.0)
                {
                    float mott; SKY_FBM3(mott, N * 3.0 + 2.0, 4)
                    float3 rock = lerp(_PlanetColorB.rgb, _PlanetColorA.rgb, smoothstep(0.3, 0.7, mott));
                    // craters at two sizes: dark floors, bright rims
                    float c1, c2; float3 cid;
                    SkyVoronoi3(N * 5.0, c1, c2, cid);
                    float sz = 0.25 + 0.2 * SkyHash13(cid);
                    float rim = (c1 - sz) / 0.05;
                    rock *= lerp(0.65, 1.0, smoothstep(sz * 0.6, sz, c1)) + 0.35 * exp(-rim * rim);
                    SkyVoronoi3(N * 13.0 + 7.0, c1, c2, cid);
                    rock *= lerp(0.8, 1.0, smoothstep(0.15, 0.3, c1));

                    // One side has broken off. Past a ragged fracture line the surface is gone; a few chunks still
                    // cling on past the line, and cracks run into the intact surface near it.
                    float jag = SkyNoise3(N * 9.0 + 5.0);
                    float beyond = dot(N, B) + (mott - 0.5) * 0.4 + (jag - 0.5) * 0.12 - 0.62;  // > 0: broken off
                    float f1, f2; float3 piece;
                    SkyVoronoi3(N * 4.0 + 1.0, f1, f2, piece);
                    float fh = SkyHash13(piece + 3.3);
                    bool clinging = beyond > 0.0 && beyond < 0.22 && fh > 0.72;          // a chunk that hasn't fallen yet
                    bool gone = beyond > 0.0 && !clinging;
                    float nearBreak = saturate(1.0 - abs(beyond) / 0.28);
                    float crack = (1.0 - smoothstep(0.0, 0.012 + 0.03 * nearBreak, f2 - f1)) * nearBreak;
                    if (clinging) crack = max(crack, 1.0 - smoothstep(0.0, 0.05, f2 - f1));   // a gap all round it
                    float3 n2 = clinging ? normalize(N + (SkyHash33(piece) - 0.5) * 0.6) : N;  // a loose, tilted chunk
                    float mu = saturate(dot(N, -d));

                    float ndl = dot(n2, L);
                    float light = smoothstep(-0.1, 0.5, ndl);
                    // ring shadow
                    float3 H = d * tp;
                    float la = dot(L, A);
                    if (abs(la) > 1e-3)
                    {
                        float s = dot(P - H, A) / la;
                        if (s > 0.0) light *= 1.0 - 0.5 * RingDensity(length(H + L * s - P) / r);
                    }
                    planetCol = rock * (0.025 + light) * (0.55 + 0.45 * sqrt(mu));
                    planetCol *= 1.0 - 0.85 * crack;                                      // dark cracks
                    planetCol += _CoreGlow.rgb * 0.1 * crack * nearBreak * nearBreak;     // a faint glow deep inside
                    if (beyond < 0.0) planetCol *= 1.0 - 0.55 * saturate(1.0 + beyond / 0.05);   // dark broken edge
                    planetCol += float3(0.5, 0.75, 0.75) * pow(1.0 - mu, 4.0) * saturate(dot(N, L) + 0.3) * 0.25;   // thin haze
                    if (gone)
                    {
                        // Where the chunk broke away: looking in, the dark inside of the planet; at the edge, sky.
                        float depth = saturate(beyond / 0.35);
                        cover *= smoothstep(0.22, 0.36, mu + (jag - 0.5) * 0.2);
                        float cavity; SKY_FBM3(cavity, N * 7.0, 3)
                        planetCol = _PlanetColorB.rgb * 0.09 * (0.4 + cavity) * (1.0 - 0.6 * depth)
                                  + _CoreGlow.rgb * 0.012 * depth * depth;
                    }
                }
                if (cover <= 0.0) tp = 1e6;

                // Rings: where the view ray crosses the ring plane.
                float ringA = 0.0, tr = 1e6; float3 ringCol = 0;
                float dn = dot(d, A);
                if (abs(dn) > 1e-4)
                {
                    tr = dot(P, A) / dn;
                    if (tr > 0.0)
                    {
                        float3 Q = d * tr;
                        float dens = RingDensity(length(Q - P) / r);
                        if (dens > 0.0)
                        {
                            float3 toP = P - Q;
                            float bs = dot(L, toP);
                            float ds = bs * bs - (dot(toP, toP) - r * r);
                            float lit = bs > 0.0 ? smoothstep(0.0, r * r * 0.05, -ds) * 0.85 + 0.15 : 1.0;
                            ringCol = _RingColor.rgb * (0.3 + 0.7 * abs(dot(A, L))) * lit;
                            ringA = dens * 0.7;
                        }
                    }
                }

                if (tr < tp) { col = lerp(col, planetCol, cover); col = lerp(col, ringCol, ringA); }
                else         { col = lerp(col, ringCol, ringA);   col = lerp(col, planetCol, cover); }

                // Debris drifting away from the broken side.
                float3 bs = normalize(B - P * dot(B, P));
                float3 bp = cross(P, bs);
                // every piece is at least ~0.6 planet radii out on the broken side, so skip the loop elsewhere
                int pieces = dot(d - P, bs) > 0.3 * r ? 28 : 0;
                [loop] for (int i = 0; i < pieces; i++)
                {
                    float3 h = SkyHash33(float3(i, 7.1, 2.3));
                    float dist = R * (1.0 + 2.4 * h.x * h.x) + _Time.y * 0.00015 * (0.5 + h.z);
                    dist = R + fmod(dist - R, R * 2.6);
                    float ang = (h.y - 0.5) * 1.8;
                    float3 c = normalize(P * cos(dist) + (cos(ang) * bs + sin(ang) * bp) * sin(dist));
                    float travel = (dist - R) / (R * 2.6);              // 0 at the planet .. 1 far out (then it starts again)
                    float size = R * (0.012 + 0.08 * h.z * h.z * h.z) * (1.25 - 0.35 * travel) * smoothstep(1.0, 0.85, travel) * smoothstep(0.0, 0.04, travel);
                    if (i < 4) { c = normalize(P * cos(R * (1.05 + 0.3 * h.x)) + (cos(ang) * bs + sin(ang) * bp) * sin(R * (1.05 + 0.3 * h.x))); size = R * (0.08 + 0.06 * h.z); }   // big chunks just broken off
                    if (size <= 0.0) continue;
                    if (dot(d, c) < cos(size * 1.6)) continue;
                    float tc; float3 nc;
                    float cv = Sphere(d, pxA, c, size, tc, nc);
                    if (cv <= 0.0) continue;
                    float shape = SkyNoise3(nc * 2.2 + i * 1.7);
                    float3 nb = normalize(nc + (SkyHash33(float3(i, 1, 1)) - 0.5) * 1.2);
                    float3 rc = lerp(_PlanetColorB.rgb, _PlanetColorA.rgb, i < 4 ? 0.8 : 0.0) * (0.6 + 0.5 * SkyNoise3(nc * 6.0 + i)) * (0.03 + smoothstep(-0.1, 0.7, dot(nb, L)));
                    col = lerp(col, rc, cv * smoothstep(0.32, 0.42, shape));   // ragged outline
                }

                // Storm cloud drifting in front of it.
                col = lerp(col, sky * 1.15, _Veil * cloud);
                return col;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float pxA = length(fwidth(d));                       // size of a pixel, in radians
                float2 ll = SkyDirToLatLong(d);
                float3 nightSky = tex2D(_NebulaTex, ll).rgb;
                float3 daySky = tex2D(_DayTex, ll).rgb;              // same clouds, lit by day
                float lum = dot(nightSky, float3(0.3, 0.5, 0.2));
                float cloud = smoothstep(_ClearSky * 0.6, _ClearSky * 2.5, lum);   // 0 = clear sky, 1 = cloud
                float3 sky = lerp(nightSky, daySky, _Day);
                float night = 1.0 - _Day;
                float3 col = sky;

                float flash;
                float3 bolts = Lightning(d, pxA, _Time.y, flash);
                col += sky * flash * 3.0 * night + _BoltGlow.rgb * flash * 0.04 * night;

                float above = smoothstep(-0.03, 0.04, d.y);
                float3 stars = Stars(d, pxA, 230.0, 0.04 * _StarDensity, 0.06, 0.0, 0.0)
                             + Stars(d, pxA, 80.0, 0.08 * _StarDensity, 0.05, 0.0, 0.15)
                             + Stars(d, pxA, 30.0, 0.08 * _StarDensity, 0.035, 0.5, 0.25);
                col += stars * _StarBrightness * above * (1.0 - cloud) * night * night;
                col += Aurora(d, _Time.y * _AuroraSpeed) * (1.0 - 0.5 * cloud) * night * night;
                col += Meteors(d, pxA, _Time.y) * (1.0 - 0.7 * cloud) * night;

                // The sun by day, with a warm glow along the horizon at dawn and dusk.
                if (_Day > 0.001)
                {
                    float3 S = normalize(_SunDir.xyz);
                    float sd = dot(d, S);
                    float r = radians(_SunSize);
                    float disc = smoothstep(cos(r + pxA), cos(max(r - pxA, 0.0)), sd);
                    float glow = pow(saturate(sd), 400.0) * 0.8 + pow(saturate(sd), 24.0) * 0.2;
                    float dayCloud = smoothstep(0.45, 0.8, dot(daySky, float3(0.3, 0.5, 0.2)));
                    col += _SunColor.rgb * (disc * 5.0 * (1.0 - 0.75 * dayCloud) + glow) * _Day * above;
                    float twilight = saturate(4.0 * _Day * night);
                    float2 hd = normalize(d.xz + 1e-4), hs = normalize(S.xz + 1e-4);
                    float towardSun = pow(saturate(dot(hd, hs) * 0.5 + 0.5), 3.0);
                    col += _DawnColor.rgb * twilight * towardSun * exp(-max(d.y, 0.0) * 7.0) * 0.6 * above;
                }

                float3 noPlanet = col;
                col = Planet(d, pxA, col, cloud, sky);
                col = lerp(col, noPlanet, _Day * 0.55);              // pale, like the moon in a daytime sky
                col += bolts * (1.0 - 0.8 * _Day);

                col = lerp(col, lerp(_GroundColor.rgb, _DayGroundColor.rgb, _Day), smoothstep(0.0, -0.06, d.y));
                return float4(col * _Exposure, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
