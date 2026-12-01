#version 330 core

// Tema (varianta A): ceasul analogic, desenat in intregime de acest shader, pe un singur dreptunghi.
// p = coordonate centrate pe cadran, de la (-1, -1) la (1, 1), cu y in sus; raza cadranului este aproape 1.
// Unghiurile acelor vin din C# (uniforme, in grade, masurate de la ora 12, in sensul acelor).
// In afara cadranului alfa = 0 (materialul este transparent).

in vec2 vUV;

uniform bool uShowUV;           // tasta U: afiseaza coordonatele UV
uniform float uTime;            // timpul de joc (se opreste in pauza)

uniform float uHourAngle;       // unghiul orarului, in grade de la ora 12
uniform float uMinuteAngle;     // unghiul minutarului
uniform float uSecondAngle;     // unghiul secundarului (sare o data pe secunda)
uniform bool uShowSeconds;      // secundarul vizibil sau ascuns
uniform float uNight;           // 0 = tema de zi, 1 = tema de noapte (tranzitie Tween)
uniform vec3 uAccent;           // culoarea secundarului si a capacului central
uniform int uTickCount;         // numarul de gradatii (60)
uniform float uHandWidth;       // grosimea acelor (reglabila)
uniform float uTickLength;      // lungimea gradatiilor mari (reglabila)

out vec4 FragColor;

const float PI2 = 6.2831853;
const float FaceRadius = 0.96;
const float RimWidth = 0.045;

// Un numar pseudo-aleator in [0, 1), acelasi de fiecare data pentru acelasi punct p.
float hash(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

// Distanta de la punctul p la segmentul [a, b].
float sdSegment(vec2 p, vec2 a, vec2 b)
{
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

// Acoperirea (0..1) a unei forme cu distanta semnata sd; marginea are latimea unui pixel (aa).
float coverage(float sd, float aa)
{
    return 1.0 - smoothstep(-aa, aa, sd);
}

// Directia unui ac, dat prin unghi (grade de la ora 12, in sensul acelor).
vec2 handDir(float degrees)
{
    float r = radians(degrees);
    return vec2(sin(r), cos(r));
}

// Un ac: segment de la "coada" (in spatele centrului) pana la varf, cu o grosime.
float hand(vec2 p, float degrees, float len, float tail, float halfWidth, float aa)
{
    vec2 d = handDir(degrees);
    return coverage(sdSegment(p, -d * tail, d * len) - halfWidth, aa);
}

void main()
{
    if (uShowUV)
    {
        FragColor = vec4(vUV, 0.0, 1.0);
        return;
    }

    vec2 p = (vUV - 0.5) * 2.0;
    float r = length(p);
    float aa = max(fwidth(r), 0.0001);   // cat inseamna un pixel, in unitatile lui p

    // Paletele: zi si noapte, amestecate cu uNight.
    vec3 faceColor = mix(vec3(0.96, 0.94, 0.88), vec3(0.06, 0.08, 0.14), uNight);
    vec3 rimColor = mix(vec3(0.15, 0.17, 0.22), vec3(0.60, 0.65, 0.78), uNight);
    vec3 inkColor = mix(vec3(0.10, 0.11, 0.14), vec3(0.88, 0.90, 0.96), uNight);

    // Cadranul rotund: in afara lui alfa devine 0.
    float face = coverage(r - FaceRadius, aa);
    vec3 color = faceColor;

    // Stelute care sclipesc noaptea (se vad doar in partea de mijloc a cadranului).
    vec2 sp = p * 14.0;
    vec2 cell = floor(sp);
    float h = hash(cell);
    vec2 jitter = (vec2(hash(cell + 3.1), hash(cell + 7.7)) - 0.5) * 0.6;
    float star = step(0.94, h) * coverage(length(fract(sp) - 0.5 - jitter) - 0.07, aa * 14.0);
    float twinkle = 0.5 + 0.5 * sin(uTime * 2.0 + h * 40.0);
    float centerMask = 1.0 - smoothstep(0.5, 0.6, r);
    color = mix(color, vec3(1.0, 0.97, 0.8), star * twinkle * uNight * centerMask * 0.8);

    // Rama: inel la marginea cadranului.
    float rim = coverage(abs(r - (FaceRadius - RimWidth * 0.5)) - RimWidth * 0.5, aa);
    color = mix(color, rimColor, rim);

    // Gradatiile: unghiul de la ora 12, impartit in uTickCount sectoare; f = pozitia fata de gradatia cea mai apropiata.
    float angle = atan(p.x, p.y);
    if (angle < 0.0)
    {
        angle += PI2;
    }
    float n = float(max(uTickCount, 12));
    float k = angle / PI2 * n;
    float idx = floor(k + 0.5);          // indicele gradatiei cele mai apropiate
    float f = fract(k + 0.5) - 0.5;      // in [-0.5, 0.5): distanta pana la ea, in gradatii
    bool isMajor = mod(idx, n / 12.0) < 0.5;   // fiecare a cincea gradatie (orele) este mai mare

    float tickOuter = FaceRadius - RimWidth - 0.025;
    float len = isMajor ? uTickLength : uTickLength * 0.5;
    float halfW = isMajor ? 0.016 : 0.007;
    float dTan = abs(f) * (PI2 / n) * r;                       // distanta de-a lungul arcului, in unitati de lungime
    vec2 q = vec2(dTan, r - (tickOuter - len * 0.5));          // (tangential, radial) fata de centrul gradatiei
    vec2 dd = abs(q) - vec2(halfW, len * 0.5);
    float sdTick = length(max(dd, 0.0)) + min(max(dd.x, dd.y), 0.0);   // distanta pana la un dreptunghi
    color = mix(color, inkColor, coverage(sdTick, aa));

    // Acele.
    float w = uHandWidth;
    color = mix(color, inkColor, hand(p, uHourAngle, 0.45, 0.08, w * 1.8, aa));
    color = mix(color, inkColor, hand(p, uMinuteAngle, 0.68, 0.10, w * 1.2, aa));
    if (uShowSeconds)
    {
        color = mix(color, uAccent, hand(p, uSecondAngle, 0.78, 0.18, w * 0.5, aa));
    }

    // Capacul din centru, cu o pulsatie foarte mica (o data pe secunda de joc).
    float capRadius = 0.05 + 0.004 * sin(uTime * PI2);
    color = mix(color, uAccent, coverage(r - capRadius, aa));

    FragColor = vec4(color, face);
}
