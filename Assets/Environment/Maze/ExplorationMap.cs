using System;
using UnityEngine;

public class ExplorationMap : MonoBehaviour
{
    [Serializable]
    public class ZoneInfo
    {
        public int number;
        public int sector;
        public float x;
        public float z;
    }

    [Serializable]
    public class GateInfo
    {
        public float x;
        public float z;
        public float ax;
        public float az;
        public float width;
        public int zoneA;
        public int zoneB;
        public bool locked;
    }

    [Serializable]
    public class Data
    {
        public float x0;
        public float z0;
        public float size;
        public int grid;
        public float groundY;
        public float hubX;
        public float hubZ;
        public float hubRadius;
        public string[] sectorNames;
        public Color[] sectorColors;
        public ZoneInfo[] zones;
        public GateInfo[] gates;
        public string cells;
    }

    public const string ArtResource = "MazeMap";
    public const string DataResource = "MazeMapData";
    public const int Hub = 16;
    public const int Outside = 31;
    public const int WallFlag = 64;

    const float LaneWidth = 1.7f;
    const float Feather = 1.6f;

    public float revealRadius = 3.6f;
    public float stepDistance = 0.4f;
    [Range(0f, 1f)] public float throughWalls = 0.3f;
    public float maxHeight = 1.5f;

    public static ExplorationMap Instance { get; private set; }
    public Data MapData { get; private set; }
    public Texture2D Art { get; private set; }
    public Texture2D Cover { get; private set; }
    public bool Ready { get { return MapData != null && Art != null && Cover != null; } }

    byte[] _cells, _reveal;
    Color32[] _base, _pixels;
    readonly int[] _total = new int[Hub + 1];
    readonly int[] _found = new int[Hub + 1];
    int _n, _seed, _strokes;
    Vector2 _last;
    bool _hasLast, _dirty;

    void Awake()
    {
        Instance = this;
        Load();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (Cover == null) return;
        if (Application.isPlaying) Destroy(Cover);
        else DestroyImmediate(Cover);
    }

    void Load()
    {
        var json = Resources.Load<TextAsset>(DataResource);
        Art = Resources.Load<Texture2D>(ArtResource);
        if (json == null || Art == null)
        {
            Debug.LogWarning("ExplorationMap: no baked map, run Tools > Environment > Bake Maze Map.");
            return;
        }
        var data = JsonUtility.FromJson<Data>(json.text);
        byte[] cells = data != null && !string.IsNullOrEmpty(data.cells) ? Convert.FromBase64String(data.cells) : null;
        if (cells == null || data.grid <= 0 || cells.Length != data.grid * data.grid)
        {
            Debug.LogWarning("ExplorationMap: the baked map data is damaged, bake it again.");
            return;
        }
        MapData = data;
        _cells = cells;
        _n = data.grid;
        _reveal = new byte[_n * _n];
        for (int i = 0; i < _cells.Length; i++)
        {
            int id = _cells[i] & 31;
            if ((_cells[i] & WallFlag) == 0 && id <= Hub) _total[id]++;
        }
        _base = MakeFoil(_n);
        _pixels = (Color32[])_base.Clone();
        Cover = new Texture2D(_n, _n, TextureFormat.RGBA32, false);
        Cover.name = "Map Cover";
        Cover.wrapMode = TextureWrapMode.Clamp;
        Cover.filterMode = FilterMode.Bilinear;
        Cover.SetPixels32(_pixels);
        Cover.Apply(false);
    }

    void Update()
    {
        if (MapData == null) return;
        Vector3 p = transform.position;
        if (Mathf.Abs(p.y - MapData.groundY) > maxHeight)
        {
            _hasLast = false;
            return;
        }
        var q = new Vector2(p.x, p.z);
        if (!_hasLast)
        {
            Paint(q, q);
            _last = q;
            _hasLast = true;
            return;
        }
        float d = Vector2.Distance(q, _last);
        if (d < stepDistance) return;
        Paint(d > revealRadius * 2f ? q : _last, q);
        _last = q;
    }

    public bool Flush()
    {
        if (!_dirty || Cover == null) return false;
        Cover.SetPixels32(_pixels);
        Cover.Apply(false);
        _dirty = false;
        return true;
    }

    public Vector2 ToUV(Vector3 world)
    {
        return new Vector2((world.x - MapData.x0) / MapData.size, (world.z - MapData.z0) / MapData.size);
    }

    public int ZoneAt(Vector3 world)
    {
        return MapData == null ? Outside : CellId(ToTexel(new Vector2(world.x, world.z)));
    }

    public float Explored(int id)
    {
        return id >= 0 && id <= Hub && _total[id] > 0 ? (float)_found[id] / _total[id] : 0f;
    }

    public float SectorExplored(int sector)
    {
        if (MapData == null || MapData.zones == null) return 0f;
        int found = 0, total = 0;
        foreach (var z in MapData.zones)
        {
            if (z.sector != sector || z.number < 1 || z.number > 15) continue;
            found += _found[z.number];
            total += _total[z.number];
        }
        return total > 0 ? (float)found / total : 0f;
    }

    public float TotalExplored()
    {
        int found = 0, total = 0;
        for (int i = 1; i <= Hub; i++)
        {
            found += _found[i];
            total += _total[i];
        }
        return total > 0 ? (float)found / total : 0f;
    }

    public bool Seen(int id)
    {
        return id >= 0 && id <= Hub && _found[id] > 0;
    }

    [ContextMenu("Reveal Whole Map (test)")]
    public void RevealAll()
    {
        if (MapData == null) return;
        for (int i = 0; i < _reveal.Length; i++)
        {
            _reveal[i] = 255;
            _pixels[i] = Shade(_base[i], 255);
        }
        Array.Copy(_total, _found, _total.Length);
        _dirty = true;
        Flush();
    }

    [ContextMenu("Reset Map")]
    public void ResetMap()
    {
        if (MapData == null) return;
        Array.Clear(_reveal, 0, _reveal.Length);
        Array.Clear(_found, 0, _found.Length);
        Array.Copy(_base, _pixels, _base.Length);
        _hasLast = false;
        _dirty = true;
        Flush();
    }

    Vector2 ToTexel(Vector2 world)
    {
        float ts = MapData.size / _n;
        return new Vector2((world.x - MapData.x0) / ts, (world.y - MapData.z0) / ts);
    }

    int CellId(Vector2 texel)
    {
        int x = Mathf.FloorToInt(texel.x), y = Mathf.FloorToInt(texel.y);
        if (x < 0 || y < 0 || x >= _n || y >= _n) return Outside;
        return _cells[y * _n + x] & 31;
    }

    void Paint(Vector2 from, Vector2 to)
    {
        float ts = MapData.size / _n;
        Vector2 a = ToTexel(from), b = ToTexel(to);
        float r = revealRadius / ts;
        float near = r * throughWalls;
        int cur = CellId(b);
        if (_strokes++ % 4 == 0) _seed++;
        Vector2 dir = b - a;
        float len = dir.magnitude;
        dir = len > 0.001f ? dir / len : new Vector2(1f, 0f);
        var nrm = new Vector2(-dir.y, dir.x);
        float reach = r * 1.4f + 2f;
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - reach));
        int x1 = Mathf.Min(_n - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + reach));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - reach));
        int y1 = Mathf.Min(_n - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + reach));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f - a.x, py = y + 0.5f - a.y;
                float t = px * dir.x + py * dir.y;
                float s = px * nrm.x + py * nrm.y;
                float o = t < 0f ? -t : (t > len ? t - len : 0f);
                float dist = Mathf.Sqrt(o * o + s * s);
                if (dist > reach) continue;
                int lane = Mathf.FloorToInt(s / LaneWidth);
                float h = Hash(lane, _seed);
                float edge = h < 0.14f ? r * (1.05f + 2.2f * h) : r * (0.72f + 0.3f * Hash(lane + 7919, _seed));
                int i = y * _n + x;
                byte c = _cells[i];
                int id = c & 31;
                bool wall = (c & WallFlag) != 0;
                if (!wall && id != cur && id != Outside && cur != Outside) edge = Mathf.Min(edge, near);
                float v = (edge - dist) / Feather;
                if (v <= 0f) continue;
                if (v > 1f) v = 1f;
                if (dist > r * 0.4f && Hash(x >> 1, (y >> 1) + 50021) > 0.986f) v = Mathf.Min(v, 0.42f);
                byte nv = (byte)(v * 255f);
                byte old = _reveal[i];
                if (nv <= old) continue;
                _reveal[i] = nv;
                if (old < 128 && nv >= 128 && !wall && id <= Hub) _found[id]++;
                _pixels[i] = Shade(_base[i], nv);
                _dirty = true;
            }
        }
    }

    static Color32 Shade(Color32 b, byte reveal)
    {
        float r = reveal / 255f;
        float h = 4f * r * (1f - r) * 0.6f;
        return new Color32(Lift(b.r, h), Lift(b.g, h), Lift(b.b, h), (byte)(255f * (1f - r) + 0.5f));
    }

    static byte Lift(byte c, float h)
    {
        return (byte)Mathf.Min(255f, c + (255f - c) * h);
    }

    static Color32[] MakeFoil(int n)
    {
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float g = 0.21f + 0.05f * Noise(x / 26f, y / 26f) + 0.045f * Noise(x * 0.025f, y * 0.85f + 17f);
                float band = (u - v) * 2.1f + 0.15f;
                g += 0.08f * Mathf.Exp(-band * band * 4f);
                float d1 = Mathf.Abs(Mathf.Repeat((x + y) / 30f, 1f) - 0.5f);
                float d2 = Mathf.Abs(Mathf.Repeat((x - y) / 30f, 1f) - 0.5f);
                if (Mathf.Max(d1, d2) > 0.475f) g += 0.025f;
                g += (Hash(x, y) - 0.5f) * 0.035f;
                float rim = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                g *= 0.82f + 0.18f * Mathf.Clamp01(rim / 0.035f);
                px[y * n + x] = new Color(g * 0.93f, g * 0.97f, g * 1.07f, 1f);
            }
        }
        return px;
    }

    static float Noise(float x, float y)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Hash(int a, int b)
    {
        unchecked
        {
            uint h = (uint)a * 374761393u + (uint)b * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
