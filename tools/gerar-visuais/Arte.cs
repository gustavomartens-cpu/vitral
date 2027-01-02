using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.MathF;

/// As artes dos visuais prontos, feitas só por código: são do projeto, sem imagem de terceiros.
/// Coordenadas: u = (x - W/2)/H (centro 0), v = y/H (0 no alto, 1 embaixo). Cores em luz linear.
static class Arte
{
    public static readonly (string Nome, Func<float, float, Vector3> Cor)[] Todas =
        [("aurora", Aurora), ("dunas", Dunas), ("neblina", Neblina), ("onix", Onix), ("rosacea", Rosacea), ("mare", Mare)];

    // ---- base ----
    static float Lin(float s) => s <= 0.04045f ? s / 12.92f : Pow((s + 0.055f) / 1.055f, 2.4f);
    static float Gama(float l) => l <= 0.0031308f ? l * 12.92f : 1.055f * Pow(l, 1 / 2.4f) - 0.055f;
    public static Vector3 C(int rgb) => new(Lin((rgb >> 16 & 255) / 255f), Lin((rgb >> 8 & 255) / 255f), Lin((rgb & 255) / 255f));
    static float Sat(float x) => Math.Clamp(x, 0, 1);
    static float SS(float a, float b, float x) { float t = Sat((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * Sat(t);
    static uint H(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; h *= 2246822519u; return h ^ (h >> 13); }
    static float R(int x, int y, int s) => H(x, y, s) / 4294967295f;
    static float G(int ix, int iy, float fx, float fy, int s) { float a = R(ix, iy, s) * Tau; return Cos(a) * fx + Sin(a) * fy; }
    static float N(float x, float y, int s)
    {
        int ix = (int)Floor(x), iy = (int)Floor(y); float fx = x - ix, fy = y - iy;
        float a = fx * fx * fx * (fx * (fx * 6 - 15) + 10), b = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        float p = G(ix, iy, fx, fy, s), q = G(ix + 1, iy, fx - 1, fy, s), r = G(ix, iy + 1, fx, fy - 1, s), t = G(ix + 1, iy + 1, fx - 1, fy - 1, s);
        return 1.4f * (p + (q - p) * a + (r - p) * b + (p - q - r + t) * a * b);
    }
    static float F(float x, float y, int s, int o, float g = 0.5f) { float v = 0, a = 1, z = 0; for (int i = 0; i < o; i++) { v += a * N(x, y, s + i); z += a; a *= g; x = x * 2.03f + 7.1f; y = y * 2.03f + 3.7f; } return v / z * 1.3f; }
    static Vector3 Rampa(float t, params (float P, Vector3 C)[] r)
    {
        if (t <= r[0].P) return r[0].C;
        for (int i = 1; i < r.Length; i++) if (t <= r[i].P) { float k = (t - r[i - 1].P) / (r[i].P - r[i - 1].P); return Vector3.Lerp(r[i - 1].C, r[i].C, k * k * (3 - 2 * k)); }
        return r[^1].C;
    }

    // ---- Aurora: céu de noite, cortinas de luz, serra e lago ----
    static readonly (float, Vector3)[] CeuA = [(0, C(0x050818)), (0.35f, C(0x081431)), (0.62f, C(0x0E2C4C)), (0.74f, C(0x1A4F63))];
    static Vector3 CeuAurora(float u, float v, bool estrelas)
    {
        var c = Rampa(v, CeuA);
        if (estrelas)
        {
            const float g = 62; int cx = (int)Floor(u * g), cy = (int)Floor(v * g); float e = 0;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
            {
                int a = cx + i, b = cy + j; if (R(a, b, 5) < 0.62f) continue;
                float dx = u * g - a - R(a, b, 6), dy = v * g - b - R(a, b, 7), m = R(a, b, 8); m = 0.05f + m * m * m * m * m * 1.1f;
                e += m * Exp(-(dx * dx + dy * dy) / (0.0016f + 0.0035f * m));
            }
            c += new Vector3(0.85f, 0.92f, 1) * e * (1 - SS(0.45f, 0.72f, v));
        }
        for (int k = 0; k < 3; k++)
        {
            float x = u * (1.0f + 0.15f * k) + k * 3.3f;
            float baseY = 0.56f - 0.09f * k + 0.10f * Sin(x * 2.1f + k * 1.7f) + 0.10f * F(x * 1.3f, k * 5.1f, 20 + k, 3) + 0.16f * u * (k == 1 ? -1 : 1);
            float d = baseY - v; if (d < -0.06f) continue;
            float raio = 0.62f + 0.38f * N(x * 26 + 2 * N(x * 5, v * 1.2f, 31), v * 0.7f, 33 + k) + 0.25f * N(x * 70, v * 0.9f, 36 + k);
            float alto = 0.11f + 0.10f * (0.5f + 0.5f * N(x * 2.6f, 9, 40 + k));
            float i = SS(-0.045f, 0.03f, d) * Exp(-Max(d, 0) / alto) * Sat(raio) * (0.55f + 0.45f * N(x * 1.7f, 2, 44 + k) + 0.25f);
            var cor = Vector3.Lerp(C(0x3DF5B0), Vector3.Lerp(C(0x25B7C9), C(0x8C4DE8), SS(0.14f, 0.36f, d)), SS(0.02f, 0.17f, d));
            c += cor * i * (k == 0 ? 0.85f : k == 1 ? 0.34f : 0.10f);
        }
        return c;
    }
    static float Serra(float u, float y, float a, float f, int s) => y - a * (1 - 2 * Abs(F(u * f, 1.5f, s, 6, 0.52f))) ;
    static Vector3 TerraAurora(float u, float v, bool est)
    {
        var c = CeuAurora(u, v, est);
        float h1 = Serra(u, 0.72f, 0.10f, 1.5f, 61), h2 = Serra(u, 0.775f, 0.085f, 2.1f, 71);
        if (v > h1) c = Mix(C(0x14364C), C(0x1F5266), SS(0.0f, 0.13f, v - h1));
        if (v > h2) c = Mix(C(0x081726), C(0x0D2636), SS(0, 0.09f, v - h2));
        return c;
    }
    static Vector3 Aurora(float u, float v)
    {
        const float agua = 0.80f;
        if (v < agua) return TerraAurora(u, v, true);
        float p = (v - agua) / (1 - agua);
        float onda = (0.002f + 0.012f * p) * F(u * (22 - 13 * p), v * (190 - 110 * p), 81, 3);
        var r = TerraAurora(u + onda * 1.2f, agua - (v - agua) * 1.55f + onda * 2.2f, false);
        return Mix(r * 0.62f, C(0x040B16), 0.1f + 0.6f * p) + C(0x6FE8D0) * 0.05f * Exp(-Abs(v - agua) * 260);
    }

    // ---- Dunas ----
    static Vector3 Dunas(float u, float v)
    {
        var c = Rampa(v, (0, C(0xEFC7A6)), (0.24f, C(0xF8DEC3)), (0.44f, C(0xFDEFDD)));
        float ds = Sqrt((u - 0.2f) * (u - 0.2f) + (v - 0.225f) * (v - 0.225f));
        c = Mix(c, C(0xFFF8EA), 0.7f * Exp(-ds * ds * 34)); c = Mix(c, C(0xFFFCF4), SS(0.0655f, 0.064f, ds));
        for (int i = 0; i < 6; i++)
        {
            float k = i / 5f; float esp = 0.62f + 0.42f * k, px = new[] { -0.42f, 0.30f, -0.12f, 0.58f, -0.5f, 0.22f }[i], y0 = 0.47f + 0.098f * i + 0.012f * i * k;
            // picos repetidos de cada lado do pico principal, com alturas diferentes
            float x = (u - px) / esp, n = Floor(x + 0.5f), q = x - n, al = (0.085f + 0.035f * k) * (n == 0 ? 1 : 0.45f + 0.4f * R((int)n, i, 91));
            float perfil = q < 0 ? Pow(0.5f + 0.5f * Cos(q * Tau), 1.15f) : Pow(0.5f + 0.5f * Cos(q * Tau), 1.9f);
            float crista = y0 - al * perfil + 0.012f * Sin(u * 2.3f + i * 2);
            if (v < crista) continue;
            float d = v - crista;
            // a aresta serpenteia do pico até a base e separa o sol da sombra
            float e = (v - (y0 - al)) / (al + 0.16f), ar = 0.17f * Sin(e * 5.2f + i * 0.9f) * SS(0, 0.35f, e) - 0.16f * e;
            float lado = (q - ar) * esp;
            float sombra = SS(0.004f + 0.05f * e * e, -0.004f - 0.05f * e * e, lado) * (1 - 0.75f * SS(0.35f, 1.15f, e)) * SS(-0.5f, -0.20f, q);
            var sol = Vector3.Lerp(C(0xF9DDBD), C(0xEFA971), k); var esc = Vector3.Lerp(C(0xDDAC8C), C(0x9C4C36), k);
            sol = Mix(sol, Vector3.Lerp(C(0xF0CBA6), C(0xD9855A), k), SS(0.0f, 0.22f, d));
            var z = Mix(sol, esc, sombra);
            z = Mix(z, C(0xFFEBD0), 0.45f * Exp(-Abs(lado) * 210) * (1 - SS(0.3f, 0.9f, e)));
            z *= 1 + 0.05f * k * Sin((v + 0.05f * N(u * 3, v * 5, 93) + 0.18f * u) * 330 * (1.25f - 0.5f * k)) * SS(0.01f, 0.07f, d) * Sat(0.5f + N(u * 3, v * 5, 95 + i));
            c = Mix(z, C(0xFBE6CF), (1 - k) * 0.42f);
        }
        return c;
    }

    // ---- Neblina: serras em camadas, com pinheiros na frente ----
    static float Pinheiros(float u, float esc, int s)
    {
        float x = u / esc, m = 0; int c = (int)Floor(x);
        for (int i = c - 2; i <= c + 2; i++)
        {
            float px = i + 0.5f + 0.7f * (R(i, 1, s) - 0.5f), h = (1.1f + 2.3f * R(i, 2, s)) * (R(i, 3, s) < 0.16f ? 0.2f : 1), dx = Abs(x - px);
            float larg = 0.26f * h; if (dx > larg) continue;
            float t = 1 - dx / larg; // perfil em degraus: os galhos
            float deg = t * 9, fr = deg - Floor(deg); t = (Floor(deg) + Pow(fr, 2.2f)) / 9 ; 
            m = Max(m, h * t);
        }
        return m * esc;
    }
    static Vector3 Neblina(float u, float v)
    {
        var c = Rampa(v, (0, C(0xB4CAD4)), (0.3f, C(0xDCE5E4)), (0.5f, C(0xF5F0E5)));
        float ds = (u + 0.12f) * (u + 0.12f) + (v - 0.33f) * (v - 0.33f); c = Mix(c, C(0xFFF9EC), 0.85f * Exp(-ds * 16));
        var fog = C(0xEDF1EE);
        for (int i = 0; i < 7; i++)
        {
            float k = i / 6f, y0 = 0.40f + 0.084f * i, a = 0.085f + 0.02f * k, f = 1.15f + 0.30f * i;
            float r = y0 - a * (1 - 2.1f * Abs(F(u * f + i * 4.7f, 0.5f + i, 110 + i * 9, i < 4 ? 6 : 3, 0.46f))) + 0.05f * (i % 2 == 0 ? u : -u);
            if (i == 6) r = 0.90f - 0.06f * Cos(u * 2.2f + 0.5f) * -1 - 0.03f * N(u * 2, 1, 166);
            float topo = r - (i < 4 ? 0 : Pinheiros(u, 0.0062f + 0.0052f * (i - 4) * (i - 3) * 0.5f, 150 + i));
            if (v < topo) continue;
            var cor = Rampa(k, (0, C(0xBFD0D5)), (0.35f, C(0x98B2B9)), (0.7f, C(0x517279)), (1, C(0x1E3A40)));
            // a bruma deita no vale: depende da altura na tela, não do contorno
            float vale = y0 + 0.045f + 0.02f * F(u * 2.2f, i, 170 + i, 3);
            float bruma = SS(vale - 0.11f, vale + 0.03f, v + 0.02f * F(u * 3, v * 10, 180 + i, 4)) * (i == 6 ? 0 : 0.95f - 0.25f * k);
            c = Mix(cor, fog, bruma);
        }
        return c;
    }

    // ---- Ônix: dobras de tecido preto com luz rasante ----
    static float Alt(float u, float v)
    {
        float wx = u + 0.28f * F(u * 0.9f + 3, v * 0.9f, 201, 2), wy = v + 0.28f * F(u * 0.9f, v * 0.9f + 8, 205, 2);
        float s = wx * 0.78f + wy * 1.05f;
        float a = Sin(s * 7.2f + 1.5f * N(wx * 1.1f, wy * 1.1f, 209)), b = Sin((wx * 0.5f - wy * 0.9f) * 5 + 2 * N(wx, wy, 213));
        return 0.085f * (a > 0 ? Pow(a, 0.8f) : a * 0.8f) + 0.035f * b + 0.02f * N(wx * 3, wy * 1.6f, 217);
    }
    static Vector3 Onix(float u, float v)
    {
        // faixas que se sobrepõem: cada uma tem uma aresta clara e cai para o preto
        float wx = u + 0.20f * N(u * 0.8f + 3, v * 0.8f, 201), wy = v + 0.20f * N(u * 0.8f, v * 0.8f + 8, 205);
        float fi = (wx * 0.55f + wy * 1.0f + 0.16f * Sin(wx * 2.6f + 0.6f) - 0.05f * Sin(wx * 5.1f)) * 5.2f + 20;
        int n = (int)Floor(fi); float t = fi - n;
        float luz = Exp(-Pow((u - (-0.55f + 1.25f * R(n, 3, 221))) / 0.52f, 2)); // onde a luz bate nesta faixa
        float forca = 0.25f + 0.9f * luz;
        var c = C(0x07080A) + C(0x4B4F59) * (Exp(-t * 4.2f) * 0.55f * forca) + C(0xC7CCD8) * (Exp(-t * 46) * 0.20f * forca * luz);
        c *= 1 - 0.72f * Exp(-(1 - t) * 7.5f); c *= 0.28f + 0.72f * SS(0.07f, 0.28f, v); // o alto mais escuro: a ilha sem fundo fica em cima
         // sombra que a faixa seguinte projeta
        return c;
    }

    // ---- Rosácea: vitral em anéis em volta do sol, com o mar embaixo ----
    static readonly Vector2 Sol = new(0, 0.5f); static readonly Vector2[] Pts = Pontos(); static readonly Dictionary<(int, int), List<int>> Grade = MontarGrade();
    
    static Vector2[] Pontos()
    {
        var p = new List<Vector2> { Sol }; float raio = 0.085f; int anel = 0;
        while (raio < 1.25f)
        {
            int n = anel switch { 0 => 12, 1 => 12, 2 or 3 => 24, 4 or 5 or 6 => 36, _ => 48 + (anel - 7) * 6 };
            for (int i = 0; i < n; i++)
            {
                float a = (i + (anel % 2) * 0.5f) / n * Tau, j = 0.07f * Min(1, anel / 4f);
                float rr = raio * (1 + j * (R(i, anel, 301) - 0.5f)); a += j * 1.3f * (R(i, anel, 302) - 0.5f) * Tau / n * 3;
                p.Add(Sol + rr * new Vector2(Cos(a), Sin(a)));
            }
            raio += 0.062f + 0.012f * anel; anel++;
        }
        return [.. p];
    }
    static Dictionary<(int, int), List<int>> MontarGrade()
    {
        var g = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < Pts.Length; i++) { var k = ((int)Floor(Pts[i].X / 0.09f), (int)Floor(Pts[i].Y / 0.09f)); if (!g.TryGetValue(k, out var l)) g[k] = l = []; l.Add(i); }
        return g;
    }
    static Vector3 Cena(Vector2 p, int i)
    {
        float r = (p - Sol).Length(), j = R(i, 0, 311), j2 = R(i, 0, 312);
        if (i == 0) return C(0xFFE9A8);
        Vector3 c;
        if (p.Y < 0.56f || r < 0.1f) c = Rampa(r + 0.05f * (j - 0.5f), (0.08f, C(0xFFC23D)), (0.19f, C(0xF98A2B)), (0.31f, C(0xE84A4A)), (0.45f, C(0xB52C78)), (0.62f, C(0x5E2A94)), (0.85f, C(0x29307F)), (1.1f, C(0x15245C)));
        else { c = Rampa(p.Y - 0.5f, (0.06f, C(0x1FA7A8)), (0.2f, C(0x137A9A)), (0.42f, C(0x123F7C)), (0.55f, C(0x152C60)));
            float larg = 0.055f + 0.10f * (p.Y - 0.5f); if (Abs(p.X) < larg) c = Rampa(p.Y - 0.5f, (0.08f, C(0xFFB43A)), (0.3f, C(0xF08A35)), (0.5f, C(0xC85A45))); }
        if (j2 > 0.86f) c = c * 1.55f + new Vector3(0.03f); else if (j2 < 0.12f) c *= 0.55f;
        return c * (0.72f + 0.5f * j);
    }
    static Vector3 Rosacea(float u, float v)
    {
        var p = new Vector2(u, v); int gx = (int)Floor(u / 0.09f), gy = (int)Floor(v / 0.09f);
        int m = -1; float d1 = 9;
        for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) if (Grade.TryGetValue((gx + x, gy + y), out var l)) foreach (int i in l) { float d = Vector2.DistanceSquared(p, Pts[i]); if (d < d1) { d1 = d; m = i; } }
        if (m < 0) return default;
        float borda = 9;
        for (int y = -3; y <= 3; y++) for (int x = -3; x <= 3; x++) if (Grade.TryGetValue((gx + x, gy + y), out var l)) foreach (int i in l) if (i != m) { var q = Pts[i] - Pts[m]; borda = Min(borda, Vector2.Dot((Pts[i] + Pts[m]) / 2 - p, Vector2.Normalize(q))); }
        var c = Cena(Pts[m], m);
        float dir = R(m, 1, 320) * PI, ax = Cos(dir), ay = Sin(dir);
        float vidro = 1 + 0.30f * F((u * ax + v * ay) * 22 + m, (v * ax - u * ay) * 5, 330, 3) + 0.10f * N(u * 110, v * 110, 334);
        float luz = 0.72f + 0.55f * Exp(-Vector2.DistanceSquared(p, Sol) * 3.4f);
        c *= vidro * luz * (0.55f + 0.45f * SS(0, 0.02f, borda));
        const float w = 0.0031f; float chumbo = 1 - SS(w - 0.0006f, w + 0.0006f, borda);
        float brilho = Exp(-Pow((borda - w * 0.25f) / (w * 0.35f), 2));
        return Mix(c, C(0x0B0A10) + C(0x6B6673) * brilho * 0.25f * luz, chumbo);
    }

    // ---- Maré: praia vista do alto ----
    static float Rede(float x, float y, int s) { float a = N(x + 0.6f * N(y * 0.8f, x * 0.5f, s + 3), y + 0.6f * N(x * 0.8f, y * 0.5f, s + 4), s), b = N(x * 1.6f + 5, y * 1.6f, s + 1); return Pow(1 - Sat(Abs(a) * 2.6f), 3) * 0.7f + Pow(1 - Sat(Abs(b) * 2.6f), 4) * 0.4f; }
    static Vector3 Mare(float u, float v)
    {
        float margem = 0.66f + 0.13f * u + 0.045f * Sin(u * 3.4f + 0.8f) + 0.055f * F(u * 1.9f, 3, 401, 4);
        float d = margem - v; // positivo: água
        var areia = C(0xF0DDBD) * (1 + 0.05f * F(u * 5, v * 8, 410, 4) + 0.05f * N(u * 260, v * 260, 414) + 0.022f * Sin(v * 120 + 30 * u + 8 * N(u * 3, v * 3, 416)));
        areia = Mix(areia, C(0xCFAE84), 0.75f * SS(-0.085f - 0.02f * N(u * 4, 2, 418), -0.035f, d));
        if (d < -0.006f + 0.005f * N(u * 30, v * 30, 419)) return areia;
        var agua = Rampa(d + 0.05f * F(u * 2.2f, v * 3.2f, 421, 4), (0, C(0xD3EBDA)), (0.06f, C(0x9FE3D6)), (0.18f, C(0x55CCCB)), (0.36f, C(0x1FA3B8)), (0.7f, C(0x0B6E97)));
        agua *= 1 + (0.55f * Rede(u * 15, v * 22, 431) + 0.3f * Rede(u * 34, v * 46, 437) - 0.22f) * 0.55f * (1 - 0.6f * SS(0.1f, 0.55f, d));
        float esp = 0;
        for (int k = 0; k < 3; k++)
        {
            float pos = new[] { 0.0f, 0.085f, 0.19f }[k] + (0.018f + 0.012f * k) * F(u * (3 + k), 7, 441 + k * 5, 3), q = d - pos;
            float forca = k == 0 ? 1 : Sat(0.55f + 0.9f * N(u * 2.3f, 4, 455 + k));
            float frente = SS(-0.004f, 0.002f, q) * Exp(-Max(q, 0) / 0.010f);
            float renda = SS(-0.002f, 0.01f, q) * Exp(-Max(q, 0) / (0.034f - 0.006f * k)) * SS(0.30f, 0.62f, Rede(u * 30, v * 36, 461 + k) + 0.25f * N(u * 90, v * 90, 466));
            esp = Max(esp, forca * Sat(frente * 1.25f + renda * 1.1f));
        }
        return Mix(agua, C(0xFDFEFB), esp);
    }

    // ---- render ----
    public static BitmapSource Render(Func<float, float, Vector3> f, int w, int h, int ss)
    {
        var px = new byte[w * h * 3];
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                var s = Vector3.Zero;
                for (int j = 0; j < ss; j++) for (int i = 0; i < ss; i++)
                { var q = f((x + (i + 0.5f) / ss - w / 2f) / h, (y + (j + 0.5f) / ss) / h); s += Vector3.Clamp(q, Vector3.Zero, Vector3.One); }
                s /= ss * ss;
                float grao = (R(x, y, 901) + R(x, y, 902) - 1) * 1.1f; // grão fino: evita faixas nos degradês
                int o = (y * w + x) * 3;
                px[o] = (byte)Math.Clamp(Gama(s.Z) * 255 + grao + 0.5f, 0, 255); px[o + 1] = (byte)Math.Clamp(Gama(s.Y) * 255 + grao + 0.5f, 0, 255); px[o + 2] = (byte)Math.Clamp(Gama(s.X) * 255 + grao + 0.5f, 0, 255);
            }
        });
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr24, null, px, w * 3); b.Freeze(); return b;
    }
}
