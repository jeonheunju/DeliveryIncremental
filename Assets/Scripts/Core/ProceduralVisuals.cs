using System.Collections.Generic;
using UnityEngine;

namespace OneSecondDelivery.Core
{
    public enum MaterialThemeGroup
    {
        None = 0,
        Ground = 1,
        Road = 2,
        RoadMarking = 3,
        Park = 4,
        Water = 5,
        Mountain = 6,
        Continent = 7,
        Building0 = 8,
        Building1 = 9,
        Building2 = 10,
        Building3 = 11,
        StreetLamp = 12
    }

    /// <summary>
    /// 프로시저럴 머티리얼(테마 실시간 전환·HDR 네온/가로등 발광), 메쉬(피라미드/프리즘), 텍스처, 9-slice 스프라이트, 한글 폰트를 관리한다.
    /// </summary>
    public static class ProceduralVisuals
    {
        private struct ThemedMaterialEntry
        {
            public Material Material;
            public MaterialThemeGroup Group;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Dictionary<string, Material> LitMaterials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> SpriteMaterials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> EmissiveMaterials = new Dictionary<string, Material>();
        private static readonly List<ThemedMaterialEntry> ThemedMaterials = new List<ThemedMaterialEntry>();
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<int, Font> Fonts = new Dictionary<int, Font>();

        private static Mesh _pyramidMesh;
        private static Mesh _beveledDiamondMesh;
        private static Material _litTemplateMat;
        private static Material _emissiveTemplateMat;

        public static float CurrentDarkBlend { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            LitMaterials.Clear();
            SpriteMaterials.Clear();
            EmissiveMaterials.Clear();
            ThemedMaterials.Clear();
            Textures.Clear();
            Sprites.Clear();
            Fonts.Clear();
            _pyramidMesh = null;
            _beveledDiamondMesh = null;
            _litTemplateMat = null;
            _emissiveTemplateMat = null;
            CurrentDarkBlend = 0f;
        }

        public static float SmoothStep01(float edge0, float edge1, float x)
        {
            float span = edge1 - edge0;
            if (Mathf.Abs(span) < 0.00001f) return x >= edge0 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / span);
            return t * t * (3f - 2f * t);
        }

        public static Mesh GetPyramidMesh()
        {
            if (_pyramidMesh != null) return _pyramidMesh;

            var mesh = new Mesh { name = "ProceduralPyramid" };
            Vector3 apex = new Vector3(0f, 1f, 0f);
            Vector3 fl = new Vector3(-0.5f, 0f, 0.5f);
            Vector3 fr = new Vector3(0.5f, 0f, 0.5f);
            Vector3 br = new Vector3(0.5f, 0f, -0.5f);
            Vector3 bl = new Vector3(-0.5f, 0f, -0.5f);

            mesh.vertices = new[]
            {
                // Front
                fl, fr, apex,
                // Right
                fr, br, apex,
                // Back
                br, bl, apex,
                // Left
                bl, fl, apex,
                // Bottom
                bl, br, fr,
                bl, fr, fl
            };

            mesh.triangles = new[]
            {
                0, 1, 2,
                3, 4, 5,
                6, 7, 8,
                9, 10, 11,
                12, 13, 14,
                15, 16, 17
            };

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _pyramidMesh = mesh;
            return _pyramidMesh;
        }

        public static Mesh GetBeveledDiamondMesh()
        {
            if (_beveledDiamondMesh != null) return _beveledDiamondMesh;

            var mesh = new Mesh { name = "ProceduralDiamond" };
            Vector3 top = new Vector3(0f, 0.6f, 0f);
            Vector3 bot = new Vector3(0f, -0.6f, 0f);
            Vector3 n = new Vector3(0f, 0f, 0.5f);
            Vector3 e = new Vector3(0.5f, 0f, 0f);
            Vector3 s = new Vector3(0f, 0f, -0.5f);
            Vector3 w = new Vector3(-0.5f, 0f, 0f);

            mesh.vertices = new[]
            {
                n, e, top,  e, s, top,  s, w, top,  w, n, top,
                e, n, bot,  s, e, bot,  w, s, bot,  n, w, bot
            };
            mesh.triangles = new[]
            {
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11,
                12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _beveledDiamondMesh = mesh;
            return _beveledDiamondMesh;
        }

        public static GameObject CreatePyramidObject(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = GetPyramidMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Material GetLitTemplateMaterial()
        {
            if (_litTemplateMat == null)
            {
                _litTemplateMat = Resources.Load<Material>("ProceduralLitTemplate");
            }
            return _litTemplateMat;
        }

        private static Material GetEmissiveTemplateMaterial()
        {
            if (_emissiveTemplateMat == null)
            {
                _emissiveTemplateMat = Resources.Load<Material>("ProceduralEmissiveTemplate");
            }
            return _emissiveTemplateMat;
        }

        public static Shader ResolveLitShader()
        {
            Material tpl = GetLitTemplateMaterial();
            if (tpl != null && tpl.shader != null) return tpl.shader;
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null) return s;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null &&
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial != null)
            {
                return UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
            }
            s = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            if (s != null) return s;

            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Shader fallback = tmp.GetComponent<MeshRenderer>().sharedMaterial.shader;
            if (Application.isPlaying) Object.Destroy(tmp);
            else Object.DestroyImmediate(tmp);
            return fallback;
        }

        public static Shader ResolveSpriteShader()
        {
            Shader s = Shader.Find("Sprites/Default");
            if (s != null) return s;
            s = Shader.Find("UI/Default") ?? Shader.Find("Unlit/Transparent");
            return s != null ? s : ResolveLitShader();
        }

        public static Material CreateLitMaterial(
            Color color,
            float smoothness = 0.10f,
            bool instancing = true,
            MaterialThemeGroup themeGroup = MaterialThemeGroup.None)
        {
            Color32 c32 = color;
            string key = $"{c32.r}_{c32.g}_{c32.b}_{c32.a}_{Mathf.RoundToInt(smoothness * 100f)}_{instancing}_{(int)themeGroup}";
            if (LitMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            bool needsDynamicEmission = themeGroup == MaterialThemeGroup.StreetLamp
                || themeGroup == MaterialThemeGroup.Road
                || themeGroup == MaterialThemeGroup.RoadMarking;

            Material template = needsDynamicEmission ? GetEmissiveTemplateMaterial() : GetLitTemplateMaterial();
            Material mat = template != null
                ? new Material(template)
                : new Material(ResolveLitShader());
            mat.name = $"LitMat_{themeGroup}_{ColorUtility.ToHtmlStringRGBA(color)}";
            mat.enableInstancing = instancing;

            ApplyBaseColor(mat, color);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            if (mat.HasProperty(GlossinessId)) mat.SetFloat(GlossinessId, smoothness);
            if (needsDynamicEmission && mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, Color.black);
            }

            LitMaterials[key] = mat;
            if (themeGroup != MaterialThemeGroup.None)
            {
                ThemedMaterials.Add(new ThemedMaterialEntry { Material = mat, Group = themeGroup });
            }

            return mat;
        }

        public static Material CreateEmissiveMaterial(
            Color baseColor,
            Color emissionColor,
            float emissionIntensity = 2.0f,
            float smoothness = 0.25f)
        {
            Color32 b32 = baseColor;
            Color32 e32 = emissionColor;
            string key = $"EM_{b32.r}_{b32.g}_{b32.b}_{e32.r}_{e32.g}_{e32.b}_{Mathf.RoundToInt(emissionIntensity * 10f)}";
            if (EmissiveMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material template = GetEmissiveTemplateMaterial();
            Material mat = template != null
                ? new Material(template)
                : new Material(ResolveLitShader());
            mat.name = $"EmissiveMat_{ColorUtility.ToHtmlStringRGB(emissionColor)}";
            mat.enableInstancing = true;

            ApplyBaseColor(mat, baseColor);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            if (mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, emissionColor * emissionIntensity);
            }

            EmissiveMaterials[key] = mat;
            return mat;
        }

        public static Material CreateSpriteMaterial(Color color, Texture2D texture = null)
        {
            Color32 c32 = color;
            int texId = texture != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(texture) : 0;
            string key = $"SPR_{c32.r}_{c32.g}_{c32.b}_{c32.a}_{texId}";
            if (SpriteMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Shader shader = ResolveSpriteShader();

            var mat = new Material(shader)
            {
                name = $"SpriteMat_{ColorUtility.ToHtmlStringRGBA(color)}",
                color = color
            };

            if (texture != null) mat.mainTexture = texture;

            SpriteMaterials[key] = mat;
            return mat;
        }

        public static void SetDarkModeBlend(float darkBlend, GameConfig config)
        {
            if (config == null) return;
            CurrentDarkBlend = Mathf.Clamp01(darkBlend);

            for (int i = ThemedMaterials.Count - 1; i >= 0; i--)
            {
                ThemedMaterialEntry entry = ThemedMaterials[i];
                if (entry.Material == null)
                {
                    ThemedMaterials.RemoveAt(i);
                    continue;
                }

                Color day = GetDayColor(entry.Group, config);
                Color night = GetNightColor(entry.Group, config);
                Color blended = Color.Lerp(day, night, CurrentDarkBlend);
                ApplyBaseColor(entry.Material, blended);

                if (entry.Material.HasProperty(EmissionColorId))
                {
                    if (entry.Group == MaterialThemeGroup.StreetLamp)
                    {
                        entry.Material.EnableKeyword("_EMISSION");
                        Color lampGlow = new Color(1f, 0.86f, 0.45f, 1f) * Mathf.Lerp(0.18f, 2.2f, CurrentDarkBlend);
                        entry.Material.SetColor(EmissionColorId, lampGlow);
                    }
                    else if (CurrentDarkBlend > 0.05f && (entry.Group == MaterialThemeGroup.Road || entry.Group == MaterialThemeGroup.RoadMarking))
                    {
                        entry.Material.EnableKeyword("_EMISSION");
                        Color roadGlow = new Color(0.10f, 0.28f, 0.42f, 1f) * (CurrentDarkBlend * 0.45f);
                        entry.Material.SetColor(EmissionColorId, roadGlow);
                    }
                    else
                    {
                        entry.Material.SetColor(EmissionColorId, Color.black);
                    }
                }
            }
        }

        private static Color GetDayColor(MaterialThemeGroup group, GameConfig config)
        {
            return group switch
            {
                MaterialThemeGroup.Ground => config.groundColor,
                MaterialThemeGroup.Road => config.roadColor,
                MaterialThemeGroup.RoadMarking => config.roadMarkingColor,
                MaterialThemeGroup.Park => config.parkColor,
                MaterialThemeGroup.Water => config.waterColor,
                MaterialThemeGroup.Mountain => config.mountainColor,
                MaterialThemeGroup.Continent => config.continentColor,
                MaterialThemeGroup.Building0 => config.buildingColors[0 % config.buildingColors.Length],
                MaterialThemeGroup.Building1 => config.buildingColors[1 % config.buildingColors.Length],
                MaterialThemeGroup.Building2 => config.buildingColors[2 % config.buildingColors.Length],
                MaterialThemeGroup.Building3 => config.buildingColors[3 % config.buildingColors.Length],
                MaterialThemeGroup.StreetLamp => new Color(0.95f, 0.92f, 0.82f, 1f),
                _ => Color.white
            };
        }

        private static Color GetNightColor(MaterialThemeGroup group, GameConfig config)
        {
            return group switch
            {
                MaterialThemeGroup.Ground => config.darkGroundColor,
                MaterialThemeGroup.Road => config.darkRoadColor,
                MaterialThemeGroup.RoadMarking => config.darkRoadMarkingColor,
                MaterialThemeGroup.Park => config.darkParkColor,
                MaterialThemeGroup.Water => config.darkWaterColor,
                MaterialThemeGroup.Mountain => config.darkMountainColor,
                MaterialThemeGroup.Continent => config.darkContinentColor,
                MaterialThemeGroup.Building0 => config.darkBuildingColors[0 % config.darkBuildingColors.Length],
                MaterialThemeGroup.Building1 => config.darkBuildingColors[1 % config.darkBuildingColors.Length],
                MaterialThemeGroup.Building2 => config.darkBuildingColors[2 % config.darkBuildingColors.Length],
                MaterialThemeGroup.Building3 => config.darkBuildingColors[3 % config.darkBuildingColors.Length],
                MaterialThemeGroup.StreetLamp => new Color(1f, 0.88f, 0.50f, 1f),
                _ => Color.black
            };
        }

        private static void ApplyBaseColor(Material mat, Color color)
        {
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
        }

        public static Texture2D CreateSoftRingTexture(int size = 256, float innerRadius = 0.72f, float outerRadius = 0.94f, float innerFillAlpha = 0.14f)
        {
            string key = $"Ring_{size}_{innerRadius:F2}_{outerRadius:F2}_{innerFillAlpha:F2}";
            if (Textures.TryGetValue(key, out Texture2D cached) && cached != null) return cached;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = key
            };

            float half = (size - 1) * 0.5f;
            float feather = Mathf.Max(0.02f, (outerRadius - innerRadius) * 0.28f);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    float alpha = 0f;
                    if (dist <= outerRadius + feather)
                    {
                        float innerEdge = SmoothStep01(innerRadius - feather, innerRadius + feather, dist);
                        float outerEdge = 1f - SmoothStep01(outerRadius - feather, outerRadius + feather, dist);
                        float ringAlpha = innerEdge * outerEdge;
                        float insideFill = dist < innerRadius
                            ? innerFillAlpha * Mathf.Lerp(0.45f, 1f, dist / Mathf.Max(0.001f, innerRadius))
                            : 0f;
                        alpha = Mathf.Clamp01(Mathf.Max(ringAlpha, insideFill));
                    }
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            Textures[key] = tex;
            return tex;
        }

        public static Texture2D CreateDashedRingTexture(int size = 256, int dashCount = 14)
        {
            string key = $"DashRing_{size}_{dashCount}";
            if (Textures.TryGetValue(key, out Texture2D cached) && cached != null) return cached;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = key
            };

            float half = (size - 1) * 0.5f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx) + Mathf.PI;
                    float sector = Mathf.Repeat(angle / (Mathf.PI * 2f) * dashCount, 1f);

                    float ring = SmoothStep01(0.74f, 0.78f, dist) * (1f - SmoothStep01(0.90f, 0.94f, dist));
                    float dashMask = sector < 0.60f ? 1f : 0f;
                    float centerFill = dist < 0.74f ? 0.08f : 0f;

                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(ring * dashMask, centerFill)));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            Textures[key] = tex;
            return tex;
        }

        public static Texture2D CreateCircleDotTexture(int size = 128, bool withWhiteBorder = true)
        {
            string key = $"Dot_{size}_{withWhiteBorder}";
            if (Textures.TryGetValue(key, out Texture2D cached) && cached != null) return cached;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = key
            };

            float half = (size - 1) * 0.5f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 1f - SmoothStep01(0.86f, 0.96f, dist);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            Textures[key] = tex;
            return tex;
        }

        public static Texture2D CreateRoundedRectTexture(int width = 128, int height = 64, int radius = 20)
        {
            string key = $"Rect_{width}_{height}_{radius}";
            if (Textures.TryGetValue(key, out Texture2D cached) && cached != null) return cached;

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = key
            };

            float r = Mathf.Min(radius, Mathf.Min(width, height) * 0.5f - 1f);
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            float innerW = halfW - r - 1f;
            float innerH = halfH - r - 1f;

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - halfW) - innerW;
                    float py = Mathf.Abs(y + 0.5f - halfH) - innerH;
                    float dx = Mathf.Max(px, 0f);
                    float dy = Mathf.Max(py, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) + Mathf.Min(Mathf.Max(px, py), 0f) - r;
                    float alpha = 1f - SmoothStep01(-1.2f, 0.8f, dist);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            Textures[key] = tex;
            return tex;
        }

        public static Sprite CreateRoundedSprite(int width = 96, int height = 64, int radius = 16)
        {
            string key = $"SprRect_{width}_{height}_{radius}";
            if (Sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            Texture2D tex = CreateRoundedRectTexture(width, height, radius);
            Vector4 border = new Vector4(radius + 2, radius + 2, radius + 2, radius + 2);
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                border);
            sprite.name = key;
            Sprites[key] = sprite;
            return sprite;
        }

        public static Sprite CreateScreenEdgeGlowSprite(int size = 256)
        {
            string key = $"SprEdgeGlow_{size}";
            if (Sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = key
            };

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                    float edge = Mathf.Max(nx, ny);
                    float alpha = SmoothStep01(0.72f, 1.0f, edge);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = key;
            Sprites[key] = sprite;
            return sprite;
        }

        private static Font _bundledKoreanFont;

        public static Font GetUIFont(int size = 18)
        {
            if (Fonts.TryGetValue(size, out Font cached) && cached != null) return cached;

            if (_bundledKoreanFont == null)
            {
                _bundledKoreanFont = Resources.Load<Font>("Fonts/NanumGothic");
            }

            Font font = _bundledKoreanFont;
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans KR", "Apple SD Gothic Neo", "Segoe UI", "Arial" },
                    size);
            }

            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Fonts[size] = font;
            return font;
        }
    }
}
