using UnityEngine;
using UnityEngine.Rendering;

namespace Nomonhan.TerrainArt
{
    /// <summary>
    /// Configures the August 1939 Mongolian Khalkhin Gol steppe lighting & atmosphere:
    /// - Crisp sunlit directional light with soft shadows
    /// - Warm steppe dust horizon fog (RenderSettings.fog)
    /// - Ambient trilight (Mongolian summer sky / dusty horizon / ochre steppe ground bounce)
    /// - Persistent blowing wind-sand ParticleSystem following the active camera
    /// - Combat VFX helper methods: sand impact plume, armor ricochet sparks, tank cook-off fire/smoke
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NomonhanAtmosphereController : MonoBehaviour
    {
        public static NomonhanAtmosphereController Instance { get; private set; }

        [Header("1939 Steppe Sunlight & Fog")]
        [SerializeField] private Color sunColor = new Color(1.00f, 0.93f, 0.80f);
        [SerializeField] private float sunIntensity = 0.78f;
        [SerializeField] private Vector3 sunEulerAngles = new Vector3(38f, -132f, 0f);

        [SerializeField] private Color horizonDustFogColor = new Color(0.76f, 0.71f, 0.60f);
        [SerializeField] private float fogDensity = 0.00095f;

        [Header("Trilight Ambient")]
        [SerializeField] private Color skyAmbient = new Color(0.36f, 0.46f, 0.58f);
        [SerializeField] private Color equatorAmbient = new Color(0.50f, 0.46f, 0.37f);
        [SerializeField] private Color groundAmbient = new Color(0.28f, 0.24f, 0.16f);

        [Header("Blowing Steppe Sand")]
        [SerializeField] private bool enableBlowingWindSand = true;

        private Light _sunLight;
        private ParticleSystem _windSandParticles;

        private static Material _dustParticleMat;
        private static Material _sparkParticleMat;
        private static Material _fireParticleMat;
        private static Material _blackSmokeMat;

        private void Awake()
        {
            Instance = this;
            ApplySteppeAtmosphere();
        }

        private void LateUpdate()
        {
            if (_windSandParticles != null && Camera.main != null)
            {
                Vector3 camPos = Camera.main.transform.position;
                _windSandParticles.transform.position = new Vector3(camPos.x - 18f, Mathf.Max(14f, camPos.y + 4f), camPos.z + 12f);
            }
        }

        public void ApplySteppeAtmosphere()
        {
            // 1. Directional Sun Light
            _sunLight = FindOrCreateSunLight();
            _sunLight.type = LightType.Directional;
            _sunLight.color = sunColor;
            _sunLight.intensity = sunIntensity;
            _sunLight.transform.rotation = Quaternion.Euler(sunEulerAngles);
            _sunLight.shadows = LightShadows.Soft;
            _sunLight.shadowStrength = 0.82f;

            // 2. Warm Mongolian Steppe Horizon Dust Fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = horizonDustFogColor;
            RenderSettings.fogDensity = fogDensity;

            // 3. Ambient Trilight
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = skyAmbient;
            RenderSettings.ambientEquatorColor = equatorAmbient;
            RenderSettings.ambientGroundColor = groundAmbient;

            Material skyMat = Resources.Load<Material>("NomonhanMaterials/SkyboxTemplate");
            if (skyMat != null)
            {
                RenderSettings.skybox = skyMat;
                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.Skybox;
                }
            }
            else if (Camera.main != null && RenderSettings.skybox == null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = new Color(0.56f, 0.66f, 0.76f);
            }

            // 4. Blowing Mongolian Wind-Sand Particle System
            if (enableBlowingWindSand && _windSandParticles == null)
            {
                _windSandParticles = BuildBlowingWindSandEmitter();
            }
        }

        // =====================================================================
        // COMBAT VFX HELPERS (Static & Callable from Gameplay Scripts)
        // =====================================================================

        /// <summary>
        /// Spawns a high-velocity shell/bullet steppe sand & dirt impact plume at world position.
        /// </summary>
        public static GameObject SpawnSandImpactPlume(Vector3 position, Vector3 surfaceNormal, float caliberScale = 1.0f)
        {
            EnsureVfxMaterials();
            float scale = Mathf.Clamp(caliberScale, 0.35f, 4.5f);
            Vector3 dir = (surfaceNormal.sqrMagnitude > 0.001f) ? surfaceNormal.normalized : Vector3.up;

            GameObject go = new GameObject("VFX_SandImpactPlume");
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(dir);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop();

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f * scale, 1.45f * scale);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f * scale, 13.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f * scale, 1.85f * scale);
            main.gravityModifier = 0.85f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.66f, 0.46f, 0.82f),
                new Color(0.46f, 0.37f, 0.25f, 0.88f));

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 95f * scale;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.angle = 24f;
            shape.radius = 0.22f * scale;

            AssignParticleMaterial(go, _dustParticleMat);
            ps.Play();

            if (Application.isPlaying)
            {
                Destroy(go, 2.5f * scale + 0.5f);
            }
            return go;
        }

        /// <summary>
        /// Spawns hot orange-white steel ricochet sparks along the deflected shell vector.
        /// </summary>
        public static GameObject SpawnArmorRicochetSparks(Vector3 position, Vector3 reflectDirection, float intensity = 1.0f)
        {
            EnsureVfxMaterials();
            float power = Mathf.Clamp(intensity, 0.4f, 3.0f);
            Vector3 dir = (reflectDirection.sqrMagnitude > 0.001f) ? reflectDirection.normalized : Vector3.up;

            GameObject go = new GameObject("VFX_ArmorRicochetSparks");
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(dir);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop();

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.16f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(10f * power, 26f * power);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 1.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.92f, 0.55f, 1.0f),
                new Color(1.0f, 0.48f, 0.12f, 1.0f));

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 160f * power;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.angle = 32f;
            shape.radius = 0.08f;

            AssignParticleMaterial(go, _sparkParticleMat);
            ps.Play();

            if (Application.isPlaying)
            {
                Destroy(go, 1.2f);
            }
            return go;
        }

        /// <summary>
        /// Spawns persistent tank ammo-rack cook-off fire jet and towering oily black smoke column.
        /// </summary>
        public static GameObject SpawnTankCookOffFireSmoke(
            Vector3 position,
            Transform attachParent = null,
            float durationSeconds = 30.0f)
        {
            EnsureVfxMaterials();

            GameObject root = new GameObject("VFX_TankCookOffFireSmoke");
            if (attachParent != null)
            {
                root.transform.SetParent(attachParent, true);
            }
            root.transform.position = position;

            // 1. Roaring turret/hatch cook-off flame jet
            GameObject fireObj = new GameObject("CookOffFlames");
            fireObj.transform.SetParent(root.transform, false);
            fireObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem firePs = fireObj.AddComponent<ParticleSystem>();
            firePs.Stop();
            ParticleSystem.MainModule fMain = firePs.main;
            fMain.duration = Mathf.Max(2f, durationSeconds);
            fMain.loop = false;
            fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.4f);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.55f);
            fMain.simulationSpace = ParticleSystemSimulationSpace.World;
            fMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.78f, 0.24f, 0.92f),
                new Color(0.95f, 0.34f, 0.08f, 0.85f));

            ParticleSystem.EmissionModule fEm = firePs.emission;
            fEm.rateOverTime = 26f;

            ParticleSystem.ShapeModule fShape = firePs.shape;
            fShape.angle = 14f;
            fShape.radius = 0.35f;

            AssignParticleMaterial(fireObj, _fireParticleMat);

            // 2. Rising oily black smoke plume drifting with NW steppe wind
            GameObject smokeObj = new GameObject("CookOffBlackSmoke");
            smokeObj.transform.SetParent(root.transform, false);
            smokeObj.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            smokeObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem smokePs = smokeObj.AddComponent<ParticleSystem>();
            smokePs.Stop();
            ParticleSystem.MainModule sMain = smokePs.main;
            sMain.duration = Mathf.Max(3f, durationSeconds + 4f);
            sMain.loop = false;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 7.5f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 4.2f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;
            sMain.startColor = new Color(0.11f, 0.10f, 0.09f, 0.78f);

            ParticleSystem.EmissionModule sEm = smokePs.emission;
            sEm.rateOverTime = 14f;

            ParticleSystem.ShapeModule sShape = smokePs.shape;
            sShape.angle = 12f;
            sShape.radius = 0.45f;

            ParticleSystem.VelocityOverLifetimeModule sVel = smokePs.velocityOverLifetime;
            sVel.enabled = true;
            sVel.space = ParticleSystemSimulationSpace.World;
            sVel.x = 2.6f;
            sVel.y = 0.8f;
            sVel.z = -1.8f;

            AssignParticleMaterial(smokeObj, _blackSmokeMat);

            firePs.Play();
            smokePs.Play();

            if (Application.isPlaying)
            {
                Destroy(root, durationSeconds + 12f);
            }

            return root;
        }

        private ParticleSystem BuildBlowingWindSandEmitter()
        {
            EnsureVfxMaterials();

            GameObject windGo = new GameObject("Nomonhan_BlowingWindSand");
            windGo.transform.SetParent(transform, false);
            windGo.transform.position = new Vector3(580f, 24f, 620f);

            ParticleSystem ps = windGo.AddComponent<ParticleSystem>();
            ps.Stop();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.42f);
            main.maxParticles = 65;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.84f, 0.76f, 0.58f, 0.08f);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 12f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.scale = new Vector3(130f, 18f, 130f);

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(6.5f, 11.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.35f, 0.45f);
            vel.z = new ParticleSystem.MinMaxCurve(-4.5f, -7.8f);

            AssignParticleMaterial(windGo, _dustParticleMat);
            ps.Play();
            return ps;
        }

        private static void AssignParticleMaterial(GameObject particleGo, Material mat)
        {
            Renderer r = particleGo.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.receiveShadows = false;
            }
        }

        private Light FindOrCreateSunLight()
        {
            Light[] existingLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            if (existingLights != null)
            {
                for (int i = 0; i < existingLights.Length; i++)
                {
                    if (existingLights[i] != null && existingLights[i].type == LightType.Directional)
                    {
                        return existingLights[i];
                    }
                }
            }

            GameObject sunGo = new GameObject("Nomonhan1939_DirectionalSun");
            sunGo.transform.SetParent(transform, false);
            return sunGo.AddComponent<Light>();
        }

        private static void EnsureVfxMaterials()
        {
            if (_dustParticleMat == null)
                _dustParticleMat = ShaderCompat.CreateParticleMaterial("Nomonhan_VFX_SteppeDust", new Color(0.82f, 0.73f, 0.54f, 0.65f), false);
            if (_sparkParticleMat == null)
                _sparkParticleMat = ShaderCompat.CreateParticleMaterial("Nomonhan_VFX_RicochetSpark", new Color(1.0f, 0.80f, 0.32f, 1.0f), true);
            if (_fireParticleMat == null)
                _fireParticleMat = ShaderCompat.CreateParticleMaterial("Nomonhan_VFX_CookOffFire", new Color(1.0f, 0.58f, 0.16f, 0.95f), true);
            if (_blackSmokeMat == null)
                _blackSmokeMat = ShaderCompat.CreateParticleMaterial("Nomonhan_VFX_BlackSmoke", new Color(0.12f, 0.11f, 0.10f, 0.78f), false);
        }
    }
}
