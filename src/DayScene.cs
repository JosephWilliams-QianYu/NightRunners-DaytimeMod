#nullable enable
using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Ronin.Day
{
    /// <summary>
    /// Daytime mode: a real sun light created at runtime plus a self-built dome sky.
    /// Deliberately does NOT touch car materials, shadow settings or the global
    /// reflection intensity knob - those caused livery loss and shadow flicker.
    /// </summary>
    internal static class DayScene
    {
        internal static bool On;

        // ---- live tuning knobs (rows, edited with PageUp/Down + Delete/End) ----
        internal static float SkyScale = 0.50f;
        internal static float CloudAlpha = 0.10f;
        internal static float FogDensity = 0.00200f;
        internal static float SunIntensity = 0.40f;
        internal static float AmbientIntensity = 2.50f;
        internal static float CarReflBright = 0.45f;

        /// <summary>Three presets, each defined by sky brightness / cloud density / sun intensity.</summary>
        internal enum SkyPreset { Clear = 0, Cloudy = 1, Overcast = 2 }

        internal static SkyPreset Preset = SkyPreset.Cloudy;

        internal static string PresetName => Preset switch
        {
            SkyPreset.Overcast => "阴天",
            SkyPreset.Clear => "晴朗",
            _ => "多云"
        };

        internal static void ApplyPresetValues()
        {
            switch (Preset)
            {
                case SkyPreset.Overcast:   // 阴天
                    SkyScale = 0.25f;
                    CloudAlpha = 0.10f;
                    SunIntensity = 0.10f;
                    break;
                case SkyPreset.Clear:      // 晴朗
                    SkyScale = 0.50f;
                    CloudAlpha = 0.00f;
                    SunIntensity = 0.45f;
                    break;
                default:                   // 多云
                    SkyScale = 0.45f;
                    CloudAlpha = 0.10f;
                    SunIntensity = 0.40f;
                    break;
            }
        }

        internal static void CyclePreset()
        {
            Preset = (SkyPreset)(((int)Preset + 1) % 3);
            ApplyPresetValues();
        }
        private const float SkyDomeRadius = 2500f;
        private const float ReflectionIntensity = 0.50f;
        private static bool _showGui = true;
        private static bool _probeLogged;

        // sky / clouds / sun
        private static GameObject? _skyGo;
        private static GameObject? _cloudGo;
        private static GameObject? _sunGo;
        private static MeshRenderer? _skyRenderer;
        private static MeshRenderer? _cloudRenderer;
        private static Material? _skyMat;
        private static Material? _cloudMat;
        private static Texture2D? _skyTex;
        private static Texture2D? _cloudTex;
        private static Light? _sun;
        private static float _cloudScroll;
        private static string _lastCamName = "";

        // sun angles (F4 cycles)
        private static readonly float[] SunElevations = { 38f, 48f, 58f, 70f };
        private static int _sunIdx = 1;

        // saved night state
        private static bool _saved;
        private static Material? _origSkybox;
        private static UnityEngine.Rendering.AmbientMode _origAmbientMode;
        private static Color _origSky, _origEquator, _origGround, _origAmbient;
        private static float _origAmbientIntensity, _origReflectionIntensity;
        private static bool _origFog;
        private static FogMode _origFogMode;
        private static Color _origFogColor;
        private static float _origFogDensity, _origFogStart, _origFogEnd;
        private static Light? _origSun;
        private static bool _shadowSaved;
        private static readonly System.Collections.Generic.List<(Light light, float intensity)>
            _dimmed = new System.Collections.Generic.List<(Light, float)>();

        // ---------------------------------------------------------------- toggle

        internal static void Toggle()
        {
            if (On) { Restore(); return; }
            try { Apply(); }
            catch (Exception e) { Plugin.L.LogError("dayscene apply: " + e); }
        }

        internal static void CycleSun()
        {
            _sunIdx = (_sunIdx + 1) % SunElevations.Length;
            Plugin.L.LogInfo("[day] sun elevation = " + SunElevations[_sunIdx]);
            ApplySunRotation();
        }

        // ---------------------------------------------------------------- apply

        private static void Apply()
        {
            var cam = ActiveCam();
            if (cam == null) { Plugin.L.LogWarning("[day] no active camera"); return; }

            CaptureOnce();
            BuildSky(cam);
            BuildClouds(cam);
            BuildSun();

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.57f, 0.70f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.64f, 0.64f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.33f, 0.29f, 0.24f);
            RenderSettings.ambientIntensity = AmbientIntensity;
            RenderSettings.reflectionIntensity = ReflectionIntensity;
            RenderSettings.sun = _sun;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.fogColor = new Color(0.70f, 0.79f, 0.89f);
            RenderSettings.fogStartDistance = 0f;
            RenderSettings.fogEndDistance = 2600f;

            RenderSettings.skybox = null;
            ApplyShadowRange();
            DimNightLights();
            On = true;
            Plugin.L.LogInfo("[day] ON  sunI=" + SunIntensity + " elev=" + SunElevations[_sunIdx]
                + " ambient=" + AmbientIntensity);
        }

        /// <summary>
        /// The night build keeps shadowDistance short, which makes the far cascade end
        /// right next to the car and coarse shadows vanish on approach. Widen the range
        /// and use four cascades; nothing else about the shadows is touched.
        /// </summary>
        private static void ApplyShadowRange()
        {
            if (_shadowSaved) return;
            _shadowSaved = true;
            try
            {
                Plugin.L.LogInfo("[day] game shadows: dist=" + QualitySettings.shadowDistance
                    + " cascades=" + QualitySettings.shadowCascades
                    + " res=" + QualitySettings.shadowResolution + " (left untouched)");
            }
            catch { }
        }

        private static void RestoreShadowRange()
        {
            _shadowSaved = false;
        }
        private static void CaptureOnce()
        {
            if (_saved) return;
            _saved = true;
            _origSkybox = RenderSettings.skybox;
            _origAmbientMode = RenderSettings.ambientMode;
            _origSky = RenderSettings.ambientSkyColor;
            _origEquator = RenderSettings.ambientEquatorColor;
            _origGround = RenderSettings.ambientGroundColor;
            _origAmbient = RenderSettings.ambientLight;
            _origAmbientIntensity = RenderSettings.ambientIntensity;
            _origReflectionIntensity = RenderSettings.reflectionIntensity;
            _origFog = RenderSettings.fog;
            _origFogMode = RenderSettings.fogMode;
            _origFogColor = RenderSettings.fogColor;
            _origFogDensity = RenderSettings.fogDensity;
            _origFogStart = RenderSettings.fogStartDistance;
            _origFogEnd = RenderSettings.fogEndDistance;
            _origSun = RenderSettings.sun;
        }

        // ---------------------------------------------------------------- sky

        private static void BuildSky(Camera cam)
        {
            if (_skyGo == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (sh == null) { Plugin.L.LogWarning("[day] no sky shader"); return; }

                _skyTex = SkyGradient(4, 256);
                _skyMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                _skyMat.SetTexture("_MainTex", _skyTex);
                _skyMat.SetColor("_Color", new Color(SkyScale, SkyScale, SkyScale, 1f));
                _skyMat.renderQueue = 1000;

                _skyGo = new GameObject("NRDaySkyDome");
                _skyGo.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(_skyGo);
                var mf = _skyGo.AddComponent<MeshFilter>();
                mf.sharedMesh = DomeMesh(SkyDomeRadius, 32, 20);
                _skyRenderer = _skyGo.AddComponent<MeshRenderer>();
                _skyRenderer.sharedMaterial = _skyMat;
                _skyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _skyRenderer.receiveShadows = false;
                Plugin.L.LogInfo("[day] sky dome built");
            }

            _skyGo.SetActive(true);
            _skyGo.transform.position = cam.transform.position;
            _skyGo.transform.rotation = Quaternion.identity;
        }

        private static void BuildClouds(Camera cam)
        {
            if (_cloudGo == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (sh == null) return;

                _cloudTex = CloudTexture(512, 256);
                _cloudMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                _cloudMat.SetTexture("_MainTex", _cloudTex);
                _cloudMat.SetColor("_Color", new Color(1f, 1f, 1f, CloudAlpha));
                _cloudMat.renderQueue = 1005;
                _cloudMat.mainTextureScale = new Vector2(5f, 2.5f);

                _cloudGo = new GameObject("NRDayCloudDome");
                _cloudGo.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(_cloudGo);
                var mf = _cloudGo.AddComponent<MeshFilter>();
                mf.sharedMesh = DomeMesh(SkyDomeRadius * 0.96f, 32, 20);
                _cloudRenderer = _cloudGo.AddComponent<MeshRenderer>();
                _cloudRenderer.sharedMaterial = _cloudMat;
                _cloudRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _cloudRenderer.receiveShadows = false;
                Plugin.L.LogInfo("[day] cloud dome built");
            }

            _cloudGo.SetActive(true);
            _cloudGo.transform.position = cam.transform.position;
            _cloudGo.transform.rotation = Quaternion.identity;
        }

        private static Texture2D SkyGradient(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Il2CppStructArray<Color>(w * h);

            var zenith = new Color(0.10f, 0.30f, 0.68f);
            var midSky = new Color(0.30f, 0.55f, 0.85f);
            var horizon = new Color(0.66f, 0.79f, 0.92f);
            var ground = new Color(0.55f, 0.55f, 0.50f);

            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                Color c;
                if (t < 0.46f) c = Color.Lerp(zenith, midSky, t / 0.46f);
                else if (t < 0.54f) c = Color.Lerp(midSky, horizon, (t - 0.46f) / 0.08f);
                else if (t < 0.60f) c = horizon;
                else c = Color.Lerp(horizon, ground, Mathf.Clamp01((t - 0.60f) / 0.20f));

                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }

            tex.SetPixels(px);
            tex.Apply();
            tex.wrapModeU = TextureWrapMode.Clamp;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return tex;
        }

        private static Texture2D CloudTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Il2CppStructArray<Color>(w * h);
            var rnd = new System.Random(20261130);
            var noise = new float[w * h];
            AddOctave(noise, w, h, 5, 0.55f, rnd);
            AddOctave(noise, w, h, 11, 0.27f, rnd);
            AddOctave(noise, w, h, 23, 0.13f, rnd);
            AddOctave(noise, w, h, 47, 0.06f, rnd);

            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float band = Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI);
                for (int x = 0; x < w; x++)
                {
                    float n = noise[y * w + x];
                    float a = Mathf.Clamp01((n - 0.30f) * 2.4f);
                    a = a * a * (3f - 2f * a);
                    a *= band * 0.92f;
                    float shade = Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(n * 1.4f));
                    px[y * w + x] = new Color(shade, shade, shade * 1.01f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return tex;
        }

        private static void AddOctave(float[] dst, int w, int h, int cells, float amp, System.Random rnd)
        {
            var grid = new float[cells * cells];
            for (int i = 0; i < grid.Length; i++) grid[i] = (float)rnd.NextDouble();
            for (int y = 0; y < h; y++)
            {
                float fy = (float)y / h * cells;
                int y0 = (int)fy;
                float ty = fy - y0;
                int y1 = (y0 + 1) % cells;
                for (int x = 0; x < w; x++)
                {
                    float fx = (float)x / w * cells;
                    int x0 = (int)fx;
                    float tx = fx - x0;
                    int x1 = (x0 + 1) % cells;
                    float v00 = grid[y0 * cells + x0];
                    float v10 = grid[y0 * cells + x1];
                    float v01 = grid[y1 * cells + x0];
                    float v11 = grid[y1 * cells + x1];
                    float sx = tx * tx * (3f - 2f * tx);
                    float sy = ty * ty * (3f - 2f * ty);
                    float a = Mathf.Lerp(v00, v10, sx);
                    float b = Mathf.Lerp(v01, v11, sx);
                    dst[y * w + x] += Mathf.Lerp(a, b, sy) * amp;
                }
            }
        }

        private static Mesh DomeMesh(float radius, int seg, int rings)
        {
            var mesh = new Mesh { name = "NRDayDome", hideFlags = HideFlags.DontUnloadUnusedAsset };
            var verts = new Vector3[(seg + 1) * (rings + 1)];
            var uvs = new Vector2[(seg + 1) * (rings + 1)];
            var tris = new int[seg * rings * 6];
            int vi = 0;
            for (int y = 0; y <= rings; y++)
            {
                float v = (float)y / rings;
                float phi = v * Mathf.PI;
                for (int x = 0; x <= seg; x++)
                {
                    float u = (float)x / seg;
                    float theta = u * Mathf.PI * 2f;
                    verts[vi] = new Vector3(
                        -Mathf.Sin(phi) * Mathf.Cos(theta) * radius,
                        Mathf.Cos(phi) * radius,
                        -Mathf.Sin(phi) * Mathf.Sin(theta) * radius);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            int ti = 0;
            for (int y = 0; y < rings; y++)
            {
                for (int x = 0; x < seg; x++)
                {
                    int a = y * (seg + 1) + x;
                    int b = a + 1;
                    int c = a + seg + 1;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- sun

        private static void BuildSun()
        {
            if (_sunGo == null)
            {
                _sunGo = new GameObject("NRDaySun");
                _sunGo.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(_sunGo);
                _sun = _sunGo.AddComponent<Light>();
                _sun.type = LightType.Directional;
                _sun.color = new Color(1f, 0.97f, 0.93f);
                _sun.intensity = SunIntensity;
                _sun.shadows = LightShadows.Soft;
                _sun.shadowStrength = 0.85f;
                _sun.bounceIntensity = 1f;
                _sun.cullingMask = ~0;
                Plugin.L.LogInfo("[day] sun light built");
            }
            _sunGo.SetActive(true);
            ApplySunRotation();
        }

        private static void ApplySunRotation()
        {
            if (_sunGo == null) return;
            float elev = SunElevations[_sunIdx];
            _sunGo.transform.rotation = Quaternion.Euler(elev, 145f, 0f);
        }

        // ---------------------------------------------------------------- lights

        private static void DimNightLights()
        {
            _dimmed.Clear();
            try
            {
                var arr = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Light>());
                for (int i = 0; i < arr.Length; i++)
                {
                    var l = arr[i].TryCast<Light>();
                    if (l == null || l == _sun) continue;
                    try
                    {
                        if (!l.gameObject.activeInHierarchy) continue;
                        if (l.type == LightType.Directional) continue;
                        if (l.intensity <= 0.001f) continue;
                        _dimmed.Add((l, l.intensity));
                        l.intensity *= 0.12f;
                    }
                    catch { }
                }
                Plugin.L.LogInfo("[day] dimmed " + _dimmed.Count + " non-directional lights to 12%");
            }
            catch (Exception e) { Plugin.L.LogWarning("[day] dim lights: " + e.Message); }
        }

        private static void RestoreNightLights()
        {
            foreach (var (light, intensity) in _dimmed)
            {
                try { if (light != null) light.intensity = intensity; } catch { }
            }
            _dimmed.Clear();
        }

        // ---------------------------------------------------------------- car reflection probe

        /// <summary>
        /// Scale the car's own reflection probe intensity. Only brightness of the
        /// environment reflection - no material is touched, so liveries stay intact.
        /// </summary>
        private static void ApplyCarReflection()
        {
            try
            {
                var arr = Resources.FindObjectsOfTypeAll(
                    Il2CppInterop.Runtime.Il2CppType.Of<PlanetJem.Environment.Reflections.CarReflection>());
                for (int i = 0; i < arr.Length; i++)
                {
                    var cr = arr[i].TryCast<PlanetJem.Environment.Reflections.CarReflection>();
                    if (cr == null) continue;

                    UnityEngine.ReflectionProbe? probe = null;
                    try { probe = cr.ReflectionProbe; } catch { }
                    if (probe != null)
                    {
                        try { probe.intensity = CarReflBright; } catch { }
                        if (!_probeLogged)
                        {
                            _probeLogged = true;
                            try
                            {
                                Plugin.L.LogInfo("[day] car probe: res=" + probe.resolution
                                    + " intensity=" + probe.intensity + " mode=" + probe.mode);
                            }
                            catch { }
                        }
                    }
                    try { cr.SetProbeBrightness(1f, true); } catch { }
                }
            }
            catch { }
        }

        // ---------------------------------------------------------------- tick

        internal static void Tick()
        {
            if (!On) return;
            try
            {
                var cam = ActiveCam();
                if (cam != null)
                {
                    var p = cam.transform.position;
                    // The camera can switch (TPS, first person, photo mode) and each one has
                    // its own far clip. A 2500 m dome disappears behind a short far plane, so
                    // shrink the domes to always sit inside the current camera's frustum.
                    float far = cam.farClipPlane;
                    float scale = 1f;
                    if (far > 1f)
                    {
                        float want = far * 0.92f;
                        if (want < SkyDomeRadius) scale = want / SkyDomeRadius;
                    }
                    var s = new Vector3(scale, scale, scale);

                    if (_skyGo != null)
                    {
                        _skyGo.transform.position = p;
                        _skyGo.transform.localScale = s;
                    }
                    if (_cloudGo != null)
                    {
                        _cloudGo.transform.position = p;
                        _cloudGo.transform.localScale = s;
                    }

                    string cn = "";
                    try { cn = cam.name; } catch { }
                    if (cn != _lastCamName)
                    {
                        _lastCamName = cn;
                        Plugin.L.LogInfo("[day] camera -> " + cn + " far=" + far + " domeScale=" + scale.ToString("0.00"));
                    }
                }

                ApplyCarReflection();

                // the game rewrites RenderSettings.skybox every frame in TimeOfDay()
                if (RenderSettings.skybox != null) RenderSettings.skybox = null;

                if (_cloudMat != null)
                {
                    _cloudScroll += Time.unscaledDeltaTime * 0.0009f;
                    if (_cloudScroll > 1000f) _cloudScroll -= 1000f;
                    _cloudMat.mainTextureOffset = new Vector2(_cloudScroll, 0.05f);
                }
            }
            catch (Exception e)
            {
                Plugin.L.LogWarning("[day] tick: " + e.Message);
                On = false;
            }
        }

        private static Camera? ActiveCam()
        {
            Camera? main = null;
            try
            {
                main = Camera.main;
                if (main != null && main.isActiveAndEnabled && main.targetTexture == null) return main;
            }
            catch { }

            Camera? best = null;
            float bestScore = -1f;
            try
            {
                var arr = Camera.allCameras;
                for (int i = 0; i < arr.Length; i++)
                {
                    var c = arr[i];
                    if (c == null) continue;
                    try
                    {
                        if (!c.isActiveAndEnabled || c.targetTexture != null) continue;
                        float score = (float)c.pixelWidth * c.pixelHeight;
                        bool isMain = false;
                        try { isMain = c.CompareTag("MainCamera"); } catch { }
                        if (isMain) score *= 4f;
                        if (score > bestScore) { bestScore = score; best = c; }
                    }
                    catch { }
                }
            }
            catch { }
            return best;
        }

        // ---------------------------------------------------------------- restore

        internal static void Restore()
        {
            On = false;
            RestoreNightLights();
            RestoreShadowRange();
            try
            {
                if (_sunGo != null) _sunGo.SetActive(false);
                if (_skyGo != null) _skyGo.SetActive(false);
                if (_cloudGo != null) _cloudGo.SetActive(false);

                if (_saved)
                {
                    RenderSettings.skybox = _origSkybox;
                    RenderSettings.ambientMode = _origAmbientMode;
                    RenderSettings.ambientSkyColor = _origSky;
                    RenderSettings.ambientEquatorColor = _origEquator;
                    RenderSettings.ambientGroundColor = _origGround;
                    RenderSettings.ambientLight = _origAmbient;
                    RenderSettings.ambientIntensity = _origAmbientIntensity;
                    RenderSettings.reflectionIntensity = _origReflectionIntensity;
                    RenderSettings.fog = _origFog;
                    RenderSettings.fogMode = _origFogMode;
                    RenderSettings.fogColor = _origFogColor;
                    RenderSettings.fogDensity = _origFogDensity;
                    RenderSettings.fogStartDistance = _origFogStart;
                    RenderSettings.fogEndDistance = _origFogEnd;
                    RenderSettings.sun = _origSun;
                }
                Plugin.L.LogInfo("[day] restored");
            }
            catch (Exception e) { Plugin.L.LogWarning("[day] restore: " + e.Message); }
        }

        // ---------------------------------------------------------------- ui

        private const int Rows = 7;
        private const int PresetRow = 0;
        private static int _row;

        private static readonly string[] RowNames =
        {
            "预设", "天空亮度", "云层浓度", "雾密度", "太阳强度", "环境光", "车漆探针"
        };

        private static float GetRow(int i)
        {
            switch (i)
            {
                case 0: return (float)(int)Preset;
                case 1: return SkyScale;
                case 2: return CloudAlpha;
                case 3: return FogDensity;
                case 4: return SunIntensity;
                case 5: return AmbientIntensity;
                default: return CarReflBright;
            }
        }

        private static void SetRow(int i, float v)
        {
            switch (i)
            {
                case 1: SkyScale = Mathf.Clamp(v, 0.20f, 2.00f); break;
                case 2: CloudAlpha = Mathf.Clamp(v, 0.00f, 1.00f); break;
                case 3: FogDensity = Mathf.Clamp(v, 0f, 0.004f); break;
                case 4: SunIntensity = Mathf.Clamp(v, 0.00f, 2.00f); break;
                case 5: AmbientIntensity = Mathf.Clamp(v, 0.00f, 3.00f); break;
                case 6: CarReflBright = Mathf.Clamp(v, 0.00f, 1.50f); break;
                default: break;
            }
        }

        private static float StepOf(int i) => i == 3 ? 0.0001f : 0.05f;

        internal static void ApplyTuning()
        {
            try
            {
                if (_skyMat != null)
                    _skyMat.SetColor("_Color", new Color(SkyScale, SkyScale, SkyScale, 1f));
                if (_cloudMat != null)
                    _cloudMat.SetColor("_Color", new Color(1f, 1f, 1f, CloudAlpha));
                if (_sun != null) _sun.intensity = SunIntensity;
                RenderSettings.ambientIntensity = AmbientIntensity;
                RenderSettings.fogDensity = FogDensity;
                RenderSettings.reflectionIntensity = ReflectionIntensity;
                ApplyCarReflection();
            }
            catch (Exception e) { Plugin.L.LogWarning("[day] apply tuning: " + e.Message); }
        }

        private static void LogTuning(string why)
        {
            Plugin.L.LogInfo("[day] tune(" + why + ") preset=" + PresetName + " sky=" + SkyScale.ToString("0.00")
                + " cloud=" + CloudAlpha.ToString("0.00")
                + " fog=" + FogDensity.ToString("0.00000")
                + " sun=" + SunIntensity.ToString("0.00")
                + " amb=" + AmbientIntensity.ToString("0.00")
                + " carrefl=" + CarReflBright.ToString("0.00"));
        }

        internal static void HandleKeys()
        {
            if (!On) return;
            bool changed = false;
            string why = "";

            try
            {
                if (Input.GetKeyDown(KeyCode.PageUp)) { _row = (_row - 1 + Rows) % Rows; changed = true; why = "row-"; }
                if (Input.GetKeyDown(KeyCode.PageDown)) { _row = (_row + 1) % Rows; changed = true; why = "row+"; }
                if (Input.GetKeyDown(KeyCode.Delete))
                {
                    if (_row == PresetRow) CyclePreset();
                    else SetRow(_row, GetRow(_row) - StepOf(_row));
                    changed = true; why = "val-";
                }
                if (Input.GetKeyDown(KeyCode.End))
                {
                    if (_row == PresetRow) CyclePreset();
                    else SetRow(_row, GetRow(_row) + StepOf(_row));
                    changed = true; why = "val+";
                }
                if (Input.GetKeyDown(KeyCode.Insert)) { changed = true; why = "print"; }
                if (Input.GetKeyDown(KeyCode.O)) { _showGui = !_showGui; }

                if (changed)
                {

                    ApplyTuning();
                    LogTuning(why);
                }
            }
            catch (Exception e) { Plugin.L.LogWarning("[day] keys: " + e.Message); }
        }

        internal static void DrawGui()
        {
            if (!On || !_showGui) return;
            try
            {
                var style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                style.normal.textColor = Color.white;
                var shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

                var sb = new System.Text.StringBuilder();
                sb.Append("白天模式  F3 开关   F4 太阳角   O 面板   Insert 记录参数\n");
                sb.Append("PageUp/PageDown 选行   Delete/End 调值（预设行切换天气）\n\n");
                for (int i = 0; i < Rows; i++)
                {
                    string mark = i == _row ? "> " : "  ";
                    float v = GetRow(i);
                    string val = i == 0
                        ? PresetName
                        : (i == 3 ? v.ToString("0.00000") : v.ToString("0.00"));
                    sb.Append(mark).Append(RowNames[i]).Append("   ").Append(val).Append("\n");
                }
                string text = sb.ToString();
                GUI.Label(new Rect(21f, 111f, 760f, 240f), text, shadow);
                GUI.Label(new Rect(20f, 110f, 760f, 240f), text, style);
            }
            catch { }
        }
    }
}
