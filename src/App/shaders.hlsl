// PinbNow 셰이더. 좌표: X 오른쪽, Y 테이블 위쪽, Z 바닥에서 위로 (mm)
cbuffer Frame : register(b0)
{
    row_major float4x4 VP; row_major float4x4 LightVP;
    float4 Eye;            // xyz, w = 시간(초)
    float4 Sun;            // 빛 방향(표면→빛), w = 세기
    float4 Amb;            // 주변광 rgb, w = 밝은 테마 정도
    float4 LP[20];         // 점광원 xyz, w = 1/반경
    float4 LC[20];         // 색
    float4 Misc;           // x = 점광원 수, y = 번쩍임, z = 틸트 어둡기
};
cbuffer Obj : register(b1) { row_major float4x4 World; float4 Tint; float4 Emis; };
Texture2D Field : register(t0); Texture2D<float> Shadow : register(t1); Texture2D T2 : register(t2);
SamplerState Lin : register(s0); SamplerComparisonState Cmp : register(s1); SamplerState Aniso : register(s2);

struct VI { float3 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD; };
struct VO { float4 h : SV_Position; float3 w : POSITION1; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD; float4 s : TEXCOORD1; };
VO VsMesh(VI i) { VO o; float4 w = mul(float4(i.p, 1), World); o.w = w.xyz; o.h = mul(w, VP); o.n = mul(float4(i.n, 0), World).xyz; o.c = i.c * Tint; o.uv = i.uv; o.s = mul(w, LightVP); return o; }
float4 VsShadow(VI i) : SV_Position { return mul(mul(float4(i.p, 1), World), LightVP); }

float Shade(float4 s)
{
    float2 u = s.xy * float2(0.5, -0.5) + 0.5; if (any(u < 0) || any(u > 1)) return 1; float r = 0; const float t = 1.0 / 2048;
    [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++) r += Shadow.SampleCmpLevelZero(Cmp, u + float2(x, y) * t * 1.3, s.z - 0.0015);
    return r / 9;
}
// 주위 풍경(반사용): 어두운 밤 + 따뜻한 등 줄 두 개
float3 Sky(float3 r)
{
    float3 c = lerp(float3(0.10, 0.09, 0.16), float3(0.30, 0.32, 0.46), saturate(r.z)); c += Amb.w * 0.35 * saturate(r.z);
    float a = smoothstep(0.10, 0.0, abs(r.x - 0.38)) + smoothstep(0.10, 0.0, abs(r.x + 0.38)); c += a * saturate(r.z * 2) * float3(2.2, 1.7, 1.1) * smoothstep(-0.2, 0.5, r.y + 0.4);
    return c;
}
float2 FieldUv(float2 w) { return float2((w.x + 257) / 514, (533.5 - w.y) / 1067); }
float3 Lit(float3 p, float3 n, float3 alb, float gloss, float sh, float refl)
{
    float3 v = normalize(Eye.xyz - p), l = Sun.xyz, h = normalize(l + v); float nl = saturate(dot(n, l));
    float3 d = Amb.rgb * (0.62 + 0.38 * n.z) + Sun.w * nl * sh; float pw = lerp(12, 260, gloss); float3 sp = pow(saturate(dot(n, h)), pw) * gloss * 1.6 * sh * Sun.w * refl;
    int cnt = (int)Misc.x; [loop] for (int i = 0; i < cnt; i++)
    { float3 q = LP[i].xyz - p; float dist = length(q); q /= max(dist, 1e-3); float at = saturate(1 - dist * LP[i].w); at *= at; d += LC[i].rgb * at * saturate(dot(n, q) * 0.8 + 0.2); sp += LC[i].rgb * at * pow(saturate(dot(n, normalize(q + v))), pw) * gloss; }
    float f = 0.04 + 0.5 * gloss * pow(1 - saturate(dot(n, v)), 5) + gloss * 0.12; f *= refl; return (alb * d + sp + Sky(reflect(-v, n)) * f) * Misc.z;
}
float4 PsField(VO i) : SV_Target
{
    float3 a = Field.Sample(Aniso, i.uv).rgb; a *= a; float3 n = float3(0, 0, 1); return float4(Lit(i.w, n, a, 0.42, Shade(i.s), 0.16), 1);
}
float4 PsMesh(VO i, bool front : SV_IsFrontFace) : SV_Target
{
    float3 n = normalize(i.n); float3 v = normalize(Eye.xyz - i.w); if (dot(n, v) < 0) n = -n;
    return float4(Lit(i.w, n, i.c.rgb, i.uv.x, Shade(i.s), n.z > 0.98 ? 0.22 : 1) + Emis.rgb * i.uv.y, i.c.a);
}
// 쇠구슬: 바닥 그림 · 등불 · 하늘을 비춤
float4 PsBall(VO i) : SV_Target
{
    float3 n = normalize(i.n), v = normalize(Eye.xyz - i.w), r = reflect(-v, n); float3 c = Sky(r); float hz = saturate(-r.z * 6);
    if (r.z < 0) { float t = i.w.z / max(-r.z, 0.03); float2 q = i.w.xy + r.xy * t; float3 a = Field.SampleLevel(Lin, FieldUv(q), 2.5).rgb; a *= a; float3 d = Amb.rgb + Sun.w * 0.7; int m = (int)Misc.x; [loop] for (int k = 0; k < m; k++) { float at = saturate(1 - length(LP[k].xyz - float3(q, 0)) * LP[k].w); d += LC[k].rgb * at * at; } c = lerp(c, a * d * 1.25, hz * saturate(1.4 - t / 260)); }
    float3 sp = 0; int cnt = (int)Misc.x; [loop] for (int j = 0; j < cnt; j++) { float3 q = LP[j].xyz - i.w; float ds = length(q); float at = saturate(1 - ds * LP[j].w); sp += LC[j].rgb * at * pow(saturate(dot(r, q / max(ds, 1e-3))), 60) * 1.8; }
    float sun = pow(saturate(dot(r, Sun.xyz)), 380) * 7 * Shade(i.s); float fr = pow(1 - saturate(dot(n, v)), 4);
    // 작은 흠집 무늬 → 구르는 모습이 보임
    float2 g = i.uv; float sc = smoothstep(0.93, 1.0, abs(sin(i.c.r * 21))) * smoothstep(0.55, 0.9, i.c.g) * 0.16;
    c = c * 1.35 + float3(0.17, 0.18, 0.21) * (0.35 + 0.65 * saturate(n.z)); return float4((c * (0.80 + 0.2 * fr) * (1 - sc) + sp + sun) * Misc.z, 1);
}
VO VsBall(VI i) { VO o; float4 w = mul(float4(i.p, 1), World); o.w = w.xyz; o.h = mul(w, VP); o.n = mul(float4(i.n, 0), World).xyz; o.c = float4(i.n * 0.5 + 0.5, 1); o.uv = i.uv; o.s = mul(w, LightVP); return o; }

// 바닥 불빛(인서트): 모양 거리 함수 + 부드러운 번짐
struct DI { float3 p : POSITION; float2 uv : TEXCOORD; float4 c : COLOR; float2 k : TEXCOORD1; };
struct DO { float4 h : SV_Position; float2 uv : TEXCOORD; float4 c : COLOR; float2 k : TEXCOORD1; float2 w : TEXCOORD2; };
DO VsDecal(DI i) { DO o; o.h = mul(float4(i.p, 1), VP); o.uv = i.uv; o.c = i.c; o.k = i.k; o.w = i.p.xy; return o; }
float Box(float2 p, float2 b) { float2 d = abs(p) - b; return length(max(d, 0)) + min(max(d.x, d.y), 0); }
float Shape(float2 p, float k)
{
    if (k < 0.5) return length(p) - 1;
    if (k < 1.5) { float2 q = float2(abs(p.x), p.y); float tri = max(dot(q, float2(0.83, 0.55)) - 0.62, -p.y - 0.35 + 0.0); float st = Box(p - float2(0, -0.62), float2(0.36, 0.34)); return min(tri, st); }
    if (k < 2.5) return Box(p, float2(1.15, 0.5)) - 0.1;
    if (k < 3.5) return max(length(p) - 0.95, 0.80 - length(p - float2(0.42, 0.18)));
    if (k < 4.5) { float a = atan2(p.y, p.x); return length(p) - (0.72 + 0.20 * smoothstep(-0.2, 0.9, cos(a * 8))); }
    if (k < 5.5) { float a = atan2(p.x, p.y); a = abs(frac(a / 1.2566 + 0.5) - 0.5) * 1.2566; float r = length(p); float2 q = float2(sin(a), cos(a)) * r; return dot(q, normalize(float2(1.0, 0.45))) - 0.42; }
    if (k < 6.5) return (abs(p.x) + abs(p.y) * 0.8) * 0.78 - 0.72;
    float body = length(p * float2(1.0, 1.0)) - 0.86; float cap = Box(p - float2(0, 0.84), float2(0.42, 0.10)); float bot = Box(p + float2(0, 0.84), float2(0.34, 0.08)); return min(body, min(cap, bot));
}
float4 PsDecal(DO i) : SV_Target
{
    float d = Shape(i.uv, i.k.x), aa = fwidth(d) + 0.02; float m = saturate(0.5 - d / aa); float lab = Field.Sample(Aniso, FieldUv(i.w)).a;
    float core = 0.65 + 0.5 * saturate(1 - length(i.uv)); float glow = exp(-max(d, 0) * 3.2) * saturate(1.9 - length(i.uv) * 0.75) * 0.22;
    float3 c = i.c.rgb * i.c.rgb; float3 hot = lerp(c, 1, 0.12); return float4((hot * m * core * lerp(0.10, 1, lab) * 2.0 + c * glow * (1 - m)) * i.k.y, 0);
}
// 불똥 · 번쩍임 (카메라를 보는 점)
float4 PsSpark(DO i) : SV_Target { float r = length(i.uv); float a = i.k.x < 0.5 ? pow(saturate(1 - r), 2.2) : smoothstep(0.16, 0.0, abs(r - 0.8)) * 0.6; return float4(i.c.rgb * a * i.k.y, 0); }

// ── 후처리 ──
struct FO { float4 h : SV_Position; float2 uv : TEXCOORD; };
FO VsFull(uint id : SV_VertexID) { FO o; o.uv = float2((id << 1) & 2, id & 2); o.h = float4(o.uv * float2(2, -2) + float2(-1, 1), 0, 1); return o; }
float4 PsDown(FO i) : SV_Target
{
    float2 t = Tint.xy; float3 c = T2.Sample(Lin, i.uv + t * float2(-1, -1)).rgb + T2.Sample(Lin, i.uv + t * float2(1, -1)).rgb + T2.Sample(Lin, i.uv + t * float2(-1, 1)).rgb + T2.Sample(Lin, i.uv + t).rgb; c *= 0.25;
    if (Tint.z > 0) { c = min(c, 12); float l = max(c.r, max(c.g, c.b)); c *= saturate((l - Tint.z) / max(l, 1e-3)); } return float4(c, 1);
}
float4 PsUp(FO i) : SV_Target
{
    float2 t = Tint.xy; float3 c = T2.Sample(Lin, i.uv).rgb * 4; c += (T2.Sample(Lin, i.uv + float2(t.x, 0)).rgb + T2.Sample(Lin, i.uv - float2(t.x, 0)).rgb + T2.Sample(Lin, i.uv + float2(0, t.y)).rgb + T2.Sample(Lin, i.uv - float2(0, t.y)).rgb) * 2;
    c += T2.Sample(Lin, i.uv + t).rgb + T2.Sample(Lin, i.uv - t).rgb + T2.Sample(Lin, i.uv + float2(t.x, -t.y)).rgb + T2.Sample(Lin, i.uv + float2(-t.x, t.y)).rgb; return float4(c / 16 * Tint.w, 1);
}
Texture2D Bloom : register(t3);
float3 Tone(float3 x) { x *= 0.92; return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14)); }
float4 PsFinal(FO i) : SV_Target
{
    float4 s = T2.SampleLevel(Lin, i.uv, 0); float3 c = Tone(s.rgb + Bloom.SampleLevel(Lin, i.uv, 0).rgb * Tint.x); c = pow(c, 1 / 2.2);
    float3 bg = Emis.rgb; float3 b = Bloom.SampleLevel(Lin, i.uv, 0).rgb * Tint.x * Tint.y; float3 o = lerp(bg + b * 0.6, c, saturate(s.a)); float n = frac(sin(dot(i.h.xy, float2(12.9898, 78.233))) * 43758.5453); return float4(o + (n - 0.5) / 255, 1);
}

// ── 2D (글자 · 상자 · 점 화면) ──
struct UI { float2 p : POSITION; float2 uv : TEXCOORD; float4 c : COLOR; float4 k : TEXCOORD1; float m : TEXCOORD2; };
struct UO { float4 h : SV_Position; float2 uv : TEXCOORD; float4 c : COLOR; float4 k : TEXCOORD1; nointerpolation float m : TEXCOORD2; };
UO VsUi(UI i) { UO o; o.h = float4(i.p.x * Tint.x * 2 - 1, 1 - i.p.y * Tint.y * 2, 0, 1); o.uv = i.uv; o.c = i.c; o.k = i.k; o.m = i.m; return o; }
Texture2D<float> Glyph : register(t4); Texture2D<float> Dots : register(t5);
float4 PsUi(UO i) : SV_Target
{
    if (i.m < 0.5) { float a = Glyph.SampleLevel(Lin, i.uv, 0); return float4(i.c.rgb, i.c.a * a); }
    if (i.m < 1.5) { float d = Box(i.uv, i.k.xy - i.k.z) - i.k.z; float a = saturate(0.5 - d); if (i.k.w > 0) a *= saturate(d + i.k.w + 0.5); return float4(i.c.rgb, i.c.a * a); }
    if (i.m < 2.5)
    {   // 점 화면: k.xy = 점 개수, c = 켜진 색
        float2 g = i.uv * i.k.xy, f = frac(g) - 0.5, cc = (floor(g) + 0.5) / i.k.xy; float v = Dots.SampleLevel(Lin, cc, 0); float px = length(float2(ddx(g.x), ddy(g.y))); float r = length(f); float m = smoothstep(0.46 + px * 0.5, 0.46 - px * 0.5, r);
        float gl = 0; [unroll] for (int y = -2; y <= 2; y++) [unroll] for (int x = -2; x <= 2; x++) { float2 o2 = float2(x, y); gl += Dots.SampleLevel(Lin, cc + o2 / i.k.xy, 0) * exp(-dot(f - o2, f - o2) * 0.9); }
        float3 on = i.c.rgb; return float4(on * (0.035 * m + v * m * 1.0) + on * gl * 0.045 + float3(0.012, 0.010, 0.012), 1);
    }
    if (i.m < 3.5) { float d = length(i.uv) - 1, a = fwidth(d); return float4(i.c.rgb, i.c.a * saturate(0.5 - d / a)); }
    { float d = Shape(i.uv, i.k.x), a = fwidth(d) + 0.001; return float4(i.c.rgb, i.c.a * saturate(0.5 - d / a)); }
}
