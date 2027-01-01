// Multi-scale wear for every surface of the city. Works in metres: world space for the city, object space for vehicles.
// _SurfaceNoise (drawn by LookSetup): R = height, G = blotches, BA = slope of R, tiling.
#ifndef GTA_WEATHERED_INCLUDED
#define GTA_WEATHERED_INCLUDED

TEXTURE2D(_SurfaceNoise); SAMPLER(sampler_SurfaceNoise);

half4 Noise(float2 p) { return SAMPLE_TEXTURE2D(_SurfaceNoise, sampler_SurfaceNoise, p); }

half3 Hash3(float2 c)
{
    float3 q = frac(c.xyx * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yxz + 33.33);
    return frac((q.xxy + q.yzz) * q.zyx);
}

// Set once per pixel by Weather: pixel size on the wall (m), directions to the eye and the sun in the wall's axes, height above the street.
static float2 gWidth, gEye, gSun;
static float gHeight;

// 0 in the joint, 1 on the stone, with the blend width following the distance; cell = which stone
half Joints(float2 p, float2 size, float joint, half offset, out float2 cell, out half2 edge)
{
    float2 q = p / size;
    q.x += offset * fmod(abs(floor(q.y)), 2.0);
    cell = floor(q);
    float2 f = (q - cell) * size;                                   // metres inside the cell
    float2 w = max(gWidth, 0.003);
    float2 lo = smoothstep(joint * 0.5 - w, joint * 0.5 + w, f), hi = smoothstep(joint * 0.5 - w, joint * 0.5 + w, size - f);
    edge = half2(hi.x - lo.x, hi.y - lo.y);                         // which way the edge falls, for the relief
    return lo.x * lo.y * hi.x * hi.y;
}

struct Wear { half3 albedo; half smooth; half metal; half2 slope; half ao; };

struct Course { half face; half shade; float2 cell; half2 edge; };

// Joints cut to a real depth (m): from the side the flank of the stone hides the bottom of the joint, and the sun's shadow falls in it.
Course Relief(float2 p, float2 size, float joint, float depth, half near)
{
    Course r;
    r.face = Joints(p, size, joint, 0.5, r.cell, r.edge);
    r.shade = 0;
    UNITY_BRANCH if (near > 0.01)
    {
        float2 c2, c3; half2 e;
        half flank = Joints(p - gEye * depth, size, joint, 0.5, c2, e) * (1 - r.face);
        half sun = Joints(p + gSun * depth, size, joint, 0.5, c3, e) * (1 - r.face);
        r.cell = flank > 0.5 ? c2 : r.cell;
        r.shade = saturate(0.45 * flank + 0.60 * sun) * near;
        r.face = max(r.face, flank * near);
    }
    return r;
}

void Bricks(inout Wear s, float2 p, half4 mid, half4 fine, half amount)
{
    const float2 size = float2(0.23, 0.078);
    half far = saturate(1.35 - max(gWidth.x, gWidth.y) * 14.0); // far away the wall fades to its mean colour, no shimmer
    Course r = Relief(p, size, 0.013, 0.012, far);
    half stone = r.face; half2 edge = r.edge;
    half3 h = Hash3(r.cell), k = Hash3(r.cell + 71.7);
    half3 c = lerp(half3(0.50, 0.235, 0.145), half3(0.62, 0.36, 0.22), h.x);
    c = lerp(c, half3(0.29, 0.15, 0.12), step(0.86, h.y) * 0.85);   // burnt
    c = lerp(c, half3(0.70, 0.52, 0.38), step(h.y, 0.09) * 0.8);    // pale
    c *= 0.74 + 0.5 * k.x;
    c *= 0.80 + 0.40 * fine.r;                                      // grain inside each brick
    c = lerp(c, c * 0.55, smoothstep(0.62, 0.80, fine.g) * k.y);    // chips
    half3 mortar = half3(0.58, 0.54, 0.48) * (0.75 + 0.4 * mid.r);
    half3 mean = half3(0.47, 0.265, 0.18) * (0.78 + 0.44 * mid.r);
    c = lerp(mean, lerp(mortar * 0.72, c, stone) * (1 - r.shade), far);
    s.ao *= lerp(1, 0.55 + 0.45 * stone, far * amount);
    s.albedo = lerp(s.albedo, c, amount);
    s.smooth = lerp(s.smooth, 0.08 + 0.16 * k.z * stone, amount);
    s.slope += (edge * 0.95 + (k.xz - 0.5) * 0.24 * stone + (fine.ba - 0.5) * 0.7 * stone) * far * amount;
}

// Dressed stone in courses: each block has its own tone, tilt and worn edges, the joints are deep
void Ashlar(inout Wear s, float2 p, half amount)
{
    half near = saturate(1.35 - max(gWidth.x, gWidth.y) * 6.0);
    half4 fine = Noise(p / 0.57 + 0.2);
    Course r = Relief(p, float2(0.66, 0.33), 0.020, 0.022, near);
    half3 h = Hash3(r.cell + 13.1);
    half3 c = s.albedo * (0.76 + 0.40 * h.x) * lerp(half3(1.07, 1.0, 0.88), half3(0.95, 0.99, 1.04), h.y);
    c *= 1 - 0.30 * smoothstep(0.60, 0.80, fine.g);                 // pits
    c = lerp(s.albedo * 0.50, c, r.face) * (1 - r.shade);
    s.albedo = lerp(s.albedo, c, near * amount);
    s.ao *= lerp(1, 0.5 + 0.5 * r.face, near * amount);
    s.slope += (r.edge * 1.0 + (h.yz - 0.5) * 0.14 * r.face + (fine.ba - 0.5) * 0.8) * near * amount;
}

// Painted render: tone at three scales, rain streaks, damp, dirt at the foot, and places where it has fallen off the bricks
void Plaster(inout Wear s, float2 p, half wall, half cloth, half pane)
{
    half4 big = Noise(p / 27.0), mid = Noise(p.yx / 6.1 + 0.37), fine = Noise(p / 1.13);
    half solid = 1 - pane;
#if defined(_SURF_BRICK)
    Bricks(s, p, mid, fine, wall);
#else
    half bare = smoothstep(0.655, 0.675, big.g * 0.45 + mid.r * 0.40 + fine.r * 0.15) * wall;
    half rim = smoothstep(0.625, 0.655, big.g * 0.45 + mid.r * 0.40 + fine.r * 0.15) * wall - bare;
    #if defined(_SURF_ASHLAR)
        #if defined(_METALLICSPECGLOSSMAP)
            Ashlar(s, p, wall * step(gHeight, 4.3) * (1 - bare));    // facades: the ground floor
        #else
            Ashlar(s, p, 1 - bare);
        #endif
    #endif
    s.albedo *= 1 + rim * 0.14;                                     // lighter broken edge
    UNITY_BRANCH if (bare > 0.01) Bricks(s, p, mid, fine, bare);
#endif
    half streak = Noise(float2(p.x / 2.3, p.y / 31.0)).g;
    s.albedo *= 1 + solid * (0.50 * (big.r - 0.5) + 0.36 * (mid.r - 0.5) + 0.24 * (fine.r - 0.5));
    s.albedo *= lerp(half3(1, 1, 1), lerp(half3(1.08, 0.99, 0.87), half3(0.92, 0.98, 1.05), smoothstep(0.3, 0.7, big.g)), wall);
    s.albedo *= 1 - solid * 0.34 * smoothstep(0.52, 0.80, streak) * (0.4 + 0.6 * mid.g);
    s.albedo = lerp(s.albedo, s.albedo * half3(0.76, 0.72, 0.64), wall * smoothstep(0.60, 0.80, mid.g));   // damp blotches
    half foot = saturate(1 - (gHeight - 0.1) / (0.7 + 1.5 * mid.r));
    s.albedo = lerp(s.albedo, s.albedo * half3(0.50, 0.44, 0.36), foot * foot * 0.85 * solid);
    s.slope += (fine.ba - 0.5) * 0.95 * solid + (mid.ba - 0.5) * 0.40 * wall;
    s.smooth *= lerp(0.80 + 0.45 * fine.r, 0.94 + 0.08 * mid.r, pane);                                      // dusty panes
    s.albedo += pane * 0.05 * smoothstep(0.55, 0.85, streak) * half3(1, 0.93, 0.82);

    // awning canvas: weave, folds, sun-bleached bands, water marks
    half weave = saturate(1.4 - max(fwidth(p.x), fwidth(p.y)) * 130.0);
    half thread = sin(p.x * 900.0) * sin(p.y * 900.0) * weave;
    half fold = sin(p.x * 17.0 + mid.r * 7.0);
    half3 canvas = lerp(s.albedo, dot(s.albedo, half3(0.33, 0.45, 0.22)) * half3(1.12, 1.04, 0.92), 0.10 + 0.45 * smoothstep(0.35, 0.75, mid.g));
    canvas *= (1 + 0.10 * fold + 0.10 * thread) * (0.78 + 0.44 * fine.r);
    s.albedo = lerp(s.albedo, canvas, cloth);
    s.slope.x += cloth * cos(p.x * 17.0 + mid.r * 7.0) * 0.16;
    s.smooth = lerp(s.smooth, 0.05, cloth);
}

// Stone and concrete: worn pale and smooth where people walk, stained, cracked
void Stone(inout Wear s, float2 p, half amount)
{
    half4 big = Noise(p / 19.0), mid = Noise(p.yx / 4.3 + 0.61), fine = Noise(p / 0.83);
    s.albedo *= 1 + amount * (0.44 * (big.r - 0.5) + 0.36 * (mid.r - 0.5) + 0.26 * (fine.r - 0.5));
    s.albedo *= lerp(half3(1.05, 1.0, 0.92), half3(0.94, 0.98, 1.03), big.g);
    half worn = smoothstep(0.50, 0.75, big.g * 0.6 + mid.g * 0.4) * amount;
    s.albedo *= 1 + 0.13 * worn; s.smooth = saturate(s.smooth * (0.65 + 0.7 * mid.r) + 0.13 * worn);
    s.albedo *= 1 - amount * 0.40 * smoothstep(0.66, 0.82, mid.g);                                           // stains
    half crack = (1 - smoothstep(0.0, 0.012 + fwidth(mid.r), abs(mid.r - 0.5))) * smoothstep(0.52, 0.68, big.g);
    s.albedo *= 1 - amount * 0.42 * crack;
    s.slope += (fine.ba - 0.5) * 0.5 * (1 - worn) * amount;
}

void Paving(inout Wear s, float2 p)
{
    half near = saturate(1.3 - max(gWidth.x, gWidth.y) * 5.0);
    Course r = Relief(p, float2(0.8, 0.8), 0.014, 0.010, near);
    half slab = r.face; half2 edge = r.edge;
    half3 h = Hash3(r.cell);
    s.albedo *= lerp(1, (0.80 + 0.36 * h.x) * lerp(half3(1.05, 1, 0.93), half3(0.95, 0.98, 1.03), h.y), near);
    s.albedo *= lerp(1, (0.45 + 0.55 * slab) * (1 - r.shade), near);
    s.slope += (edge * 0.8 + (h.yz - 0.5) * 0.05) * near;
    Stone(s, p, 1);
}

// Tarmac: tyre-polished and dusty areas, trench repairs, cracks, oil
void Asphalt(inout Wear s, float2 p)
{
    half4 big = Noise(p / 31.0), mid = Noise(p.yx / 5.7 + 0.13), fine = Noise(p / 0.97);
    s.albedo *= 1 + 0.55 * (big.r - 0.5) + 0.40 * (mid.r - 0.5) + 0.25 * (fine.r - 0.5);
    s.albedo *= lerp(half3(1.10, 1.02, 0.90), half3(0.94, 0.98, 1.05), smoothstep(0.3, 0.7, big.g));
    float2 cell = floor(p / float2(5.3, 3.1)), f = p - cell * float2(5.3, 3.1);
    half3 h = Hash3(cell);
    float2 half_ = float2(1.0 + 1.4 * h.x, 0.5 + 0.8 * h.y), d = half_ - abs(f - float2(2.65, 1.55));
    half patch = step(0.80, h.z) * smoothstep(0.0, 0.03 + fwidth(p.x), min(d.x, d.y) + (fine.r - 0.5) * 0.05);
    s.albedo *= 1 - 0.34 * patch;
    half crack = (1 - smoothstep(0.0, 0.010 + fwidth(mid.r), abs(mid.r - 0.52))) * smoothstep(0.50, 0.64, big.g);
    s.albedo *= 1 - 0.5 * crack;
    half oil = smoothstep(0.70, 0.86, mid.g);
    s.albedo *= 1 - 0.45 * oil;
    s.smooth = saturate(s.smooth * (0.55 + 0.8 * big.r) + 0.20 * oil + 0.10 * patch);
    s.slope += (fine.ba - 0.5) * 0.35;
}

void Marking(inout Wear s, float2 p)
{
    half4 mid = Noise(p.yx / 3.7 + 0.13), fine = Noise(p / 0.61);
    half gone = smoothstep(0.52, 0.66, mid.g * 0.45 + fine.r * 0.55);
    s.albedo *= 0.82 + 0.30 * mid.r;
    s.albedo = lerp(s.albedo, half3(0.115, 0.112, 0.112) * (0.8 + 0.4 * fine.r), gone * 0.9);
    s.smooth *= 1 - 0.6 * gone;
}

// Car paint (q in metres on the car): faded clear coat, dust on top, road dirt low down, fine flake
void Paint(inout Wear s, float3 q, half3 n)
{
    half3 w = n * n;
    float2 p = w.y > 0.5 ? q.xz : (w.x > w.z ? q.zy : q.xy);
    half4 big = Noise(p / 3.1 + 0.2), mid = Noise(p.yx / 0.83 + 0.4), fine = Noise(p / 0.17);
    half near = saturate(1.3 - max(fwidth(p.x), fwidth(p.y)) * 40.0);
    s.albedo *= 1 + 0.26 * (big.r - 0.5) + 0.16 * (mid.r - 0.5) + 0.16 * (fine.r - 0.5) * near;
    half fade = saturate(n.y) * smoothstep(0.42, 0.72, big.g);
    s.albedo = lerp(s.albedo, dot(s.albedo, half3(0.3, 0.5, 0.2)) * 0.5 + s.albedo * 0.62 + 0.015, fade * 0.5);
    half low = saturate((0.62 + 0.45 * (mid.r - 0.5) - q.y) / 0.5);
    half dirt = saturate(low * low * (0.35 + 0.9 * mid.g) + 0.10 * smoothstep(0.5, 0.8, mid.g));
    s.albedo = lerp(s.albedo, half3(0.24, 0.19, 0.14) * (0.8 + 0.4 * fine.r), dirt * 0.55);
    s.smooth = saturate(s.smooth * (1 - 0.55 * dirt - 0.16 * fade) * (0.94 + 0.10 * mid.r));
    s.metal *= 1 - dirt;
}

// Leather: pebbled grain, creases, darker with handling, rubbed paler and shinier in places: satin, never a mirror
void Leather(inout Wear s, float3 q, half3 n)
{
    half3 w = n * n;
    float2 p = w.y > 0.5 ? q.xz : (w.x > w.z ? q.zy : q.xy);
    half4 big = Noise(p / 0.90 + 0.3), mid = Noise(p.yx / 0.31 + 0.1), fine = Noise(p / 0.045);
    half near = saturate(1.3 - max(gWidth.x, gWidth.y) * 220.0);
    half crease = 1 - smoothstep(0.0, 0.020, abs(mid.r - 0.5));
    half rubbed = smoothstep(0.50, 0.72, big.g);
    s.albedo *= (1 + 0.55 * (big.r - 0.5) + 0.40 * (mid.r - 0.5) + 0.35 * (fine.r - 0.5) * near) * (1 - 0.30 * crease * near);
    s.albedo = lerp(s.albedo, s.albedo * half3(1.35, 1.25, 1.10), rubbed * 0.5);
    s.smooth = saturate(s.smooth * (0.84 + 0.32 * mid.r) + 0.08 * rubbed - 0.12 * crease);
    s.slope += (fine.ba - 0.5) * 0.45 * near;
}

// Panes, lamps, chrome: clean, with faint smears that only show in the reflection
void Glass(inout Wear s, float3 q)
{
    half4 mid = Noise(q.xy / 0.9 + q.z * 0.4), fine = Noise(q.zy / 0.23);
    s.albedo *= 0.94 + 0.12 * mid.r;
    s.smooth = saturate(s.smooth * (1 - 0.05 * smoothstep(0.45, 0.80, mid.g) - 0.03 * fine.r));
}

// Wood, leaves, metal of the street furniture: tone at three scales
void Plain(inout Wear s, float3 q, half3 n)
{
    half3 w = n * n;
    float2 p = w.y > 0.5 ? q.xz : (w.x > w.z ? q.zy : q.xy);
    half4 big = Noise(p / 7.0), mid = Noise(p.yx / 1.7 + 0.3), fine = Noise(p / 0.33);
    s.albedo *= 1 + 0.45 * (big.r - 0.5) + 0.45 * (mid.r - 0.5) + 0.40 * (fine.r - 0.5);
    s.albedo *= lerp(half3(1.08, 1.0, 0.86), half3(0.93, 1.0, 1.02), smoothstep(0.3, 0.7, mid.g));
    s.smooth *= 0.6 + 0.8 * fine.r;
}

// Map of the open sky seen from the street (CityOcclusionBaker): R = part of the sky left between the buildings, G = height at
// which it opens up (x 40 m), B = distance to the nearest wall (x 8 m, less 3; negative inside). Set by CitySkyline, else ignored.
TEXTURE2D(_CitySky); SAMPLER(sampler_CitySky);
float4 _CitySkyRect;

half CityOcclusion(float3 p, half3 n)
{
    half ao = lerp(1, 0.42, saturate(-n.y * 1.6 - 0.4));                                   // undersides: balconies, lintels, cornices
    half side = saturate(1.4 - abs(n.y) * 2);
#if defined(_SURF_PLASTER) || defined(_SURF_BRICK) || defined(_SURF_STONE) || defined(_SURF_ASHLAR)
    ao *= 1 - 0.45 * side * exp(-max(p.y - 0.12, 0) / 0.32);                               // foot of the walls
#else
    ao *= 1 - 0.15 * side * exp(-max(p.y - 0.12, 0) / 0.10);                               // objects: only where they touch the ground
#endif
    UNITY_BRANCH if (_CitySkyRect.z > 0)
    {
        half3 s = SAMPLE_TEXTURE2D_LOD(_CitySky, sampler_CitySky, (p.xz + n.xz * 2.2 - _CitySkyRect.xy) * _CitySkyRect.zw, 0).rgb;
        half sky = lerp(s.r, 1, saturate(p.y / max(s.g * 40, 3)));
        ao *= lerp(0.55, 1, sky);
        half ground = saturate(n.y * 2 - 1) * saturate(2 - p.y * 2);
        ao *= 1 - 0.50 * ground * exp(-max(s.b * 8 - 3, 0) / 0.55);                        // pavement along the walls
    }
    return ao;
}

// Street lamps (NightLights): light reaching the ground from all of them, one texture for the city. _NightLight: x = lamps lit, y = part of the windows lit.
TEXTURE2D(_LampMap); SAMPLER(sampler_LampMap);
float4 _LampRect, _NightLight;

half3 LampLight(float3 p, half3 n)
{
    half on = SAMPLE_TEXTURE2D_LOD(_LampMap, sampler_LampMap, (p.xz + n.xz * 1.5 - _LampRect.xy) * _LampRect.zw, 0).r * 1.5;
    half facing = n.y > 0 ? lerp(0.50, 1, n.y) : lerp(0.50, 0.12, -n.y);
    return half3(1.0, 0.60, 0.27) * (on * facing * saturate((10.5 - p.y) / 5.0) * step(0, _LampRect.z - 1e-7));
}

// Which windows are lit, and how: warm rooms, a few cold ones
half3 WindowLight(float2 cell, float2 p, half3 inside, half pane, half floor0)
{
    half3 h = Hash3(cell + 5.3);
    half on = step(h.x, floor0 > 0.5 ? min(_NightLight.y * 1.6, 0.8) : _NightLight.y);
    half3 room = h.z > 0.82 ? half3(0.62, 0.80, 1.0) : lerp(half3(1.0, 0.56, 0.22), half3(1.0, 0.74, 0.44), h.z);
    return room * (on * pane * (0.22 + 0.5 * h.y) * saturate(0.35 + 7 * dot(inside, 0.333)) * (0.55 + 0.9 * Noise(p / 2.7 + h.xy).r));      // what the pane shows, unevenly lit
}

#if defined(_SURF_LEAF)
static half gThin;      // how much light the leaf lets through here: 1 in the blade, little in the ribs, none in the woody stem

half Rib(float d, float halfWidth, float px) { return (1 - smoothstep(halfWidth, halfWidth + px, d)) * saturate(halfWidth * 2.5 / px); }

// One leaf: x across (-1..1), y along in metres, ribs every "pitch" metres leaning towards the tip
void Blade(inout Wear s, float x, float y, float halfWidth, float stem, float pitch, float2 px)
{
    float across = abs(x) * halfWidth;
    half wood = Rib(across, stem, px.x);
    float r = (y - across * 0.8) / pitch;
    half rib = Rib(abs(frac(r) - 0.5) * pitch, pitch * 0.07, px.y) * (1 - wood);
    s.albedo = lerp(s.albedo * (1 - rib * 0.25), half3(0.23, 0.13, 0.06), wood);
    gThin = (1 - wood * 0.97) * (1 - rib * 0.72);
}

void Leaf(inout Wear s, float3 q, half3 n, float2 uv)
{
    #if defined(_FOLIAGE)       // street trees: the crown is a solid shape, covered with leaves
        half3 a = abs(n);
        float2 p = a.y > 0.6 ? q.xz : a.x > a.z ? q.zy : q.xy;
        float2 px = max(fwidth(p), 0.0015);
        half detail = saturate(1.6 - max(px.x, px.y) * 14);
        half3 base = s.albedo; half thin = 0.16, best = -1;
        for (int k = 0; k < 3; k++)                                 // three layers of leaves over one another
        {
            float2 g = p / 0.30 + k * float2(0.37, 0.61), cell = floor(g);
            half3 h = Hash3(cell + k * 31.7);
            float2 f = (g - cell - 0.5) * 0.30; float c, t; sincos(h.x * 6.28, t, c);
            f = float2(f.x * c - f.y * t, f.x * t + f.y * c);
            float y = f.y / 0.145, w = 0.062 * (1 - y * y) * (1 - 0.25 * y);       // pointed oval
            if (abs(y) < 1 && abs(f.x) < w && h.y > best)
            {
                best = h.y; s.albedo = base * (0.75 + 0.6 * h.z);
                Blade(s, f.x / w, f.y, w, 0.004, 0.030, px);
                thin = gThin * (0.45 + 0.55 * h.y);
            }
        }
        if (best < 0) s.albedo = base * 0.45;                       // between them, the inside of the crown
        gThin = lerp(0.42, thin, detail); s.albedo = lerp(base * 0.85, s.albedo, detail);
    #else                       // palm: uv = across, metres from the heart
        float x = uv.x * 2 - 1, halfWidth = 0.5 * sin(PI * min(1, uv.y / 3.6 * 1.15 + 0.08)) + 0.03;
        Blade(s, x, uv.y, halfWidth, 0.035 * (1 - uv.y / 5), 0.13, max(float2(fwidth(uv.x) * 2 * halfWidth, fwidth(uv.y)), 0.002));
    #endif
    s.smooth = 0.28;
}

/// Sun coming through the leaves, seen from their shaded side.
half3 SunThrough(half3 albedo, float3 posWS, half3 n, half3 eye)
{
    float3 sun = _MainLightPosition.xyz; half behind = saturate(dot(-eye, sun));
    #if defined(_FOLIAGE)
        half back = saturate(0.35 - dot(n, sun)) * (0.25 + 0.75 * pow(1 - saturate(dot(n, eye)), 2)); float clear = 5;     // brightest on the thin rim of the crown
    #else
        half back = saturate(-dot(n, sun)); float clear = 0.4;
    #endif
    half lit = 1;
    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float3 q = posWS + sun * clear;                             // past the leaf or the crown: only what stands beyond shades it
        half c = ComputeCascadeIndex(q);
        if (c < 4) lit = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, mul(_MainLightWorldToShadow[c], float4(q, 1)).xyz);
    #endif
    half3 tint = albedo * half3(1.15, 1.25, 0.35);                  // green and yellow pass, blue is absorbed
    return _MainLightColor.rgb * tint * (gThin * back * lit * (0.75 + 2.2 * pow(behind, 4)));
}
#endif

/// Changes albedo / smoothness in place and returns the slope of the relief in world space.
half3 Weather(inout SurfaceData sd, float3 posWS, half3 nWS, half3 eyeWS, float2 uv, half baked)
{
    Wear s; s.albedo = sd.albedo; s.smooth = sd.smoothness; s.metal = sd.metallic; s.slope = 0; s.ao = 1;
    half3 a = abs(nWS);
    // the wall's own axes: U along it, V up; on the ground x and z
    half flat = step(0.7, a.y);
    float3 U = flat > 0 ? float3(1, 0, 0) : (a.x > a.z ? float3(0, 0, 1) : float3(1, 0, 0));
    float3 V = flat > 0 ? float3(0, 0, 1) : float3(0, 1, 0);
    float2 p = float2(dot(posWS, U), dot(posWS, V));
    if (flat == 0) p.x += dot(posWS, cross(U, V)) * 0.37;           // parallel walls differ
    gWidth = fwidth(p); gHeight = posWS.y;
    half3 sunWS = _MainLightPosition.xyz;
    gEye = clamp(float2(dot(eyeWS, U), dot(eyeWS, V)) / max(dot(eyeWS, nWS), 0.3), -2, 2);
    gSun = clamp(float2(dot(sunWS, U), dot(sunWS, V)) / max(dot(sunWS, nWS), 0.3), -2, 2);

#if defined(_SURF_PLASTER) || defined(_SURF_BRICK) || defined(_SURF_ASHLAR)
    #if defined(_METALLICSPECGLOSSMAP)
        half4 id = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv);
        half pane = smoothstep(0.2, 0.4, id.r), wall = id.g, cloth = id.b;
        s.metal = pane * 0.55;
    #else
        half pane = 0, wall = 1, cloth = 0;
    #endif
    Plaster(s, p, wall, cloth, pane);
#elif defined(_SURF_STONE)
    Stone(s, p, 1);
#elif defined(_SURF_PAVING)
    if (flat > 0) Paving(s, p); else Stone(s, p, 1);
#elif defined(_SURF_ASPHALT)
    Asphalt(s, p);
#elif defined(_SURF_MARKING)
    Marking(s, p);
#elif defined(_SURF_PAINT) || defined(_SURF_PLAIN) || defined(_SURF_LEATHER) || defined(_SURF_GLASS) || defined(_SURF_LEAF)
    float3 q = mul(GetWorldToObjectMatrix(), float4(posWS, 1)).xyz;
    float4x4 o2w = GetObjectToWorldMatrix();
    q *= float3(length(o2w._m00_m10_m20), length(o2w._m01_m11_m21), length(o2w._m02_m12_m22));
    half3 n = normalize(mul((float3x3)GetWorldToObjectMatrix(), (float3)nWS));
    #if defined(_SURF_PAINT)
        Paint(s, q, n);
    #elif defined(_SURF_LEATHER)
        Leather(s, q, n);
    #elif defined(_SURF_GLASS)
        Glass(s, q);
    #elif defined(_SURF_LEAF)
        Leaf(s, q + dot(o2w._m03_m23, float2(0.37, 0.61)), n, uv);
    #else
        Plain(s, q + dot(o2w._m03_m23, float2(0.37, 0.61)), n);     // each tree or bench has its own pattern
    #endif
#endif
    sd.albedo = max(s.albedo, 0); sd.smoothness = saturate(s.smooth); sd.metallic = s.metal; 
    UNITY_BRANCH if (_NightLight.x > 0.001)
    {
        half3 glow = LampLight(posWS, nWS) * sd.albedo * s.ao * 2.2;
        #if defined(_METALLICSPECGLOSSMAP) && (defined(_SURF_PLASTER) || defined(_SURF_BRICK) || defined(_SURF_ASHLAR))
            glow += WindowLight(floor(float2(p.x / 3.3, (posWS.y - 0.15) / 3.2)) + floor(dot(posWS, cross(U, V)) / 6.0) * 17.0, p, sd.albedo, pane, step(posWS.y, 4.2)) * step(flat, 0.5);
        #elif defined(_METALLICSPECGLOSSMAP) && defined(_SURF_PLAIN)
            half far = smoothstep(0.2, 0.4, SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv).r);     // the distant city: one window per tile
            glow += WindowLight(floor(uv) + floor(dot(posWS, cross(U, V)) / 6.0) * 17.0, p, 0.1, far, 0) * step(flat, 0.5);
        #endif
        #if !defined(_EMISSION) && (defined(_SURF_PLAIN) || defined(_SURF_GLASS))
            glow += _EmissionColor.rgb;                              // street lamps, headlights, tail lights
        #endif
        sd.emission += glow * _NightLight.x;
    }
    half open = max(CityOcclusion(posWS, nWS) * baked, 0.30);       // dark, never black: some light always bounces in
    sd.occlusion *= s.ao * open;
    sd.albedo *= lerp(1, open, 0.30);                              // a little in the sun too: bounced light is missing there
    return s.slope.x * U + s.slope.y * V;
}
#endif
