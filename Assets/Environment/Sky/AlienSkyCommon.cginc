#ifndef ALIEN_SKY_COMMON_INCLUDED
#define ALIEN_SKY_COMMON_INCLUDED

#define SKY_PI 3.14159265

float SkyHash13(float3 p3)
{
    p3 = frac(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return frac((p3.x + p3.y) * p3.z);
}

float3 SkyHash33(float3 p3)
{
    p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yxz + 33.33);
    return frac((p3.xxy + p3.yxx) * p3.zyx);
}

float SkyHash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float SkyNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);
    float a = SkyHash13(i);
    float b = SkyHash13(i + float3(1, 0, 0));
    float c = SkyHash13(i + float3(0, 1, 0));
    float d = SkyHash13(i + float3(1, 1, 0));
    float e = SkyHash13(i + float3(0, 0, 1));
    float g = SkyHash13(i + float3(1, 0, 1));
    float h = SkyHash13(i + float3(0, 1, 1));
    float k = SkyHash13(i + float3(1, 1, 1));
    return lerp(lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y),
                lerp(lerp(e, g, u.x), lerp(h, k, u.x), u.y), u.z);
}

float SkyNoise2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = SkyHash12(i);
    float b = SkyHash12(i + float2(1, 0));
    float c = SkyHash12(i + float2(0, 1));
    float d = SkyHash12(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Fractal noise. Octave counts are literals at every call site, so the loops unroll.
#define SKY_FBM3(result, pos, octaves) { float3 _p = (pos); float _a = 0.5; result = 0.0; \
    [unroll] for (int _o = 0; _o < octaves; _o++) { result += _a * SkyNoise3(_p); _p = _p * 2.03 + 17.13; _a *= 0.5; } \
    result /= (1.0 - pow(0.5, octaves)); }

#define SKY_FBM2(result, pos, octaves) { float2 _p = (pos); float _a = 0.5; result = 0.0; \
    [unroll] for (int _o = 0; _o < octaves; _o++) { result += _a * SkyNoise2(_p); _p = float2(_p.x * 1.6 - _p.y * 1.2, _p.x * 1.2 + _p.y * 1.6) + 17.13; _a *= 0.5; } \
    result /= (1.0 - pow(0.5, octaves)); }

// Cellular noise: distance to the nearest and second-nearest feature point, and the nearest cell's id.
void SkyVoronoi3(float3 p, out float f1, out float f2, out float3 id)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f1 = 8.0; f2 = 8.0; id = i;
    [unroll] for (int z = -1; z <= 1; z++)
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float3 g = float3(x, y, z);
        float3 r = g + SkyHash33(i + g) - f;
        float dd = dot(r, r);
        if (dd < f1) { f2 = f1; f1 = dd; id = i + g; }
        else if (dd < f2) f2 = dd;
    }
    f1 = sqrt(f1); f2 = sqrt(f2);
}

// Lat-long (equirectangular) mapping shared by the bake and the sky: u = azimuth, v = elevation (1 = straight up).
float2 SkyDirToLatLong(float3 d)
{
    return float2(atan2(d.x, d.z) / (2.0 * SKY_PI) + 0.5, asin(clamp(d.y, -1.0, 1.0)) / SKY_PI + 0.5);
}

float3 SkyLatLongToDir(float2 uv)
{
    float az = (uv.x - 0.5) * 2.0 * SKY_PI;
    float el = (uv.y - 0.5) * SKY_PI;
    return float3(sin(az) * cos(el), sin(el), cos(az) * cos(el));
}

#endif
