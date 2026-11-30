using System.Collections.Generic;
using Nomonhan.Core;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class CaptureSectorZone : MonoBehaviour
    {
        private CaptureSectorState _coreState;
        private Transform _flagBannerTransform;
        private Renderer _flagBannerRenderer;

        public string SectorId => _coreState != null ? _coreState.SectorId : string.Empty;
        public string DisplayName => _coreState != null ? _coreState.DisplayName : string.Empty;
        public float RadiusMeters => _coreState != null ? _coreState.RadiusMeters : 65f;
        public FactionId Owner => _coreState != null ? _coreState.Owner : FactionId.Neutral;
        public float ControlValue => _coreState != null ? _coreState.ControlValue : 0f;
        public CaptureSectorState CoreState => _coreState;

        public void Initialize(CaptureSectorState coreState, System.Func<Vector3, float> heightSampler)
        {
            _coreState = coreState;
            Vector3 center = GameplayHierarchyUtil.ToUnityVector3(coreState.Center);
            if (heightSampler != null)
            {
                center.y = heightSampler(center);
                coreState.Center = GameplayHierarchyUtil.ToCoreVec3(center);
            }
            transform.position = center;

            BuildFlagpoleVisual();
            RefreshFlagVisual();
        }

        public (int ijaWeight, int ussrWeight) EvaluateSectorWeights(IReadOnlyList<IPossessableEntity> entities)
        {
            int ijaW = 0;
            int ussrW = 0;
            float radiusSq = RadiusMeters * RadiusMeters;
            Vector3 center = transform.position;

            for (int i = 0; i < entities.Count; i++)
            {
                IPossessableEntity ent = entities[i];
                if (ent == null || !ent.IsAlive || ent.EntityTransform == null)
                {
                    continue;
                }
                if (ent.Category == UnitCategory.Aircraft)
                {
                    continue;
                }

                Vector3 p = ent.EntityTransform.position;
                float dx = p.x - center.x;
                float dz = p.z - center.z;
                if (dx * dx + dz * dz > radiusSq)
                {
                    continue;
                }

                int weight = (ent.Category == UnitCategory.Tank || ent.Category == UnitCategory.ArmoredCar)
                    ? 3
                    : (ent.Category == UnitCategory.FieldArtillery ? 2 : 1);

                if (ent.Faction == FactionId.IJA)
                {
                    ijaW += weight;
                }
                else if (ent.Faction == FactionId.USSR)
                {
                    ussrW += weight;
                }
            }

            return (ijaW, ussrW);
        }

        public void RefreshFlagVisual()
        {
            if (_coreState == null || _flagBannerTransform == null)
            {
                return;
            }

            float absControl = Mathf.Abs(_coreState.ControlValue);
            float flagHeight = Mathf.Lerp(2.2f, 6.8f, absControl);
            _flagBannerTransform.localPosition = new Vector3(0.75f, flagHeight, 0f);

            if (_flagBannerRenderer != null && _flagBannerRenderer.sharedMaterial != null)
            {
                Color c;
                if (_coreState.ControlValue > 0.15f)
                {
                    c = Color.Lerp(new Color(0.85f, 0.82f, 0.75f), new Color(0.85f, 0.22f, 0.16f), absControl);
                }
                else if (_coreState.ControlValue < -0.15f)
                {
                    c = Color.Lerp(new Color(0.85f, 0.82f, 0.75f), new Color(0.72f, 0.12f, 0.12f), absControl);
                }
                else
                {
                    c = new Color(0.82f, 0.80f, 0.72f);
                }
                _flagBannerRenderer.sharedMaterial.color = c;
            }
        }

        private void BuildFlagpoleVisual()
        {
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "SectorFlagPole";
            pole.transform.SetParent(transform, false);
            pole.transform.localPosition = new Vector3(0f, 3.8f, 0f);
            pole.transform.localScale = new Vector3(0.14f, 3.8f, 0.14f);
            Renderer poleRend = pole.GetComponent<Renderer>();
            if (poleRend != null)
            {
                Material poleMat = GameplayHierarchyUtil.CreateColoredMaterial(new Color(0.36f, 0.28f, 0.18f));
                if (poleMat != null) poleRend.sharedMaterial = poleMat;
            }

            GameObject banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            banner.name = "SectorFlagBanner";
            Collider col = banner.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }
            banner.transform.SetParent(transform, false);
            banner.transform.localScale = new Vector3(1.5f, 0.9f, 0.06f);
            _flagBannerTransform = banner.transform;
            _flagBannerRenderer = banner.GetComponent<Renderer>();
            if (_flagBannerRenderer != null)
            {
                Material bannerMat = GameplayHierarchyUtil.CreateColoredMaterial(new Color(0.82f, 0.80f, 0.72f));
                if (bannerMat != null) _flagBannerRenderer.sharedMaterial = bannerMat;
            }
        }
    }
}
