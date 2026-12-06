using System.Collections;
using UnityEngine;

public class PlanetHighlighter : MonoBehaviour
{
    private Transform starContainer;
    private float haloAlpha = 0.35f;
    private float haloDepthOffset = 0.05f;
    private Color haloColor = Color.magenta;
    private float haloRadius = 3.0f;
    private float durationSeconds = 3f;
    private float fadeDurationSeconds = 0.8f;

    // Material
    private Material _sharedHaloMaterial;
    private static readonly int ColorPropId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

    public void SetStarContainer(Transform container)
    {
        starContainer = container;
    }

    public void HighlightPlanetsTemporarily()
    {
        if (starContainer == null)
        {
            return;
        }

        Material haloMat = GetOrCreateHaloMaterial();

        for (int i = 0; i < starContainer.childCount; i++)
        {
            Transform child = starContainer.GetChild(i);
            if (child == null || !child.name.StartsWith(GameConst.planetPrefix))
            {
                continue;
            }

            // Do not create duplicates
            Transform existingHalo = child.Find(GameConst.haloPrefix);
            if (existingHalo != null)
            {
                Destroy(existingHalo.gameObject);
            }

            GameObject halo = CreateHaloObject(child, haloMat);
            //StartCoroutine(RemoveHaloAfterDelay(halo, durationSeconds));
            StartCoroutine(FadeOutAndDestroy(halo, durationSeconds, fadeDurationSeconds));
        }
    }

    private GameObject CreateHaloObject(Transform parentPlanet, Material mat)
    {
        GameObject halo = new GameObject(GameConst.haloPrefix);
        halo.transform.SetParent(parentPlanet, false);
        halo.transform.localPosition = new Vector3(0f, 0f, haloDepthOffset);
        halo.transform.localRotation = Quaternion.identity;
        halo.transform.localScale = ComputeFixedScale(parentPlanet);

        MeshFilter planetMf = parentPlanet.GetComponent<MeshFilter>();
        MeshRenderer planetMr = parentPlanet.GetComponent<MeshRenderer>();
        if (planetMf != null && planetMf.sharedMesh != null)
        {
            MeshFilter haloMf = halo.AddComponent<MeshFilter>();
            haloMf.sharedMesh = planetMf.sharedMesh;

            MeshRenderer haloMr = halo.AddComponent<MeshRenderer>();
            haloMr.sharedMaterial = mat;
            haloMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            haloMr.receiveShadows = false;
            if (planetMr != null)
            {
                haloMr.sortingLayerID = planetMr.sortingLayerID;
                haloMr.sortingOrder = planetMr.sortingOrder - 1;
            }
        }
        else
        {
            SpriteRenderer planetSr = parentPlanet.GetComponent<SpriteRenderer>();
            if (planetSr != null && planetSr.sprite != null)
            {
                SpriteRenderer haloSr = halo.AddComponent<SpriteRenderer>();
                haloSr.sprite = planetSr.sprite;
                Color srColor = haloColor;
                srColor.a = haloAlpha;
                haloSr.color = srColor;
                haloSr.sortingLayerID = planetSr.sortingLayerID;
                haloSr.sortingOrder = planetSr.sortingOrder - 1;
            }
        }

        return halo;
    }

    private Vector3 ComputeFixedScale(Transform parentPlanet)
    {
        Vector3 pScale = parentPlanet.localScale;
        float sx = Mathf.Abs(pScale.x) > 1e-5f ? haloRadius / Mathf.Abs(pScale.x) : haloRadius;
        float sy = Mathf.Abs(pScale.y) > 1e-5f ? haloRadius / Mathf.Abs(pScale.y) : haloRadius;
        return new Vector3(sx, sy, 1f);
    }

    private Material GetOrCreateHaloMaterial()
    {
        Color semiTransparentColor = haloColor;
        semiTransparentColor.a = haloAlpha;

        if (_sharedHaloMaterial != null)
        {
            _sharedHaloMaterial.color = semiTransparentColor;
            if (_sharedHaloMaterial.HasProperty(BaseColorPropId))
            {
                _sharedHaloMaterial.SetColor(BaseColorPropId, semiTransparentColor);
            }
            return _sharedHaloMaterial;
        }

        Shader shader = Shader.Find("Sprites/Default")
                     ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")
                     ?? Shader.Find("Universal Render Pipeline/Unlit")
                     ?? Shader.Find("Unlit/Transparent");

        _sharedHaloMaterial = new Material(shader);
        _sharedHaloMaterial.color = semiTransparentColor;
        if (_sharedHaloMaterial.HasProperty(BaseColorPropId))
        {
            _sharedHaloMaterial.SetColor(BaseColorPropId, semiTransparentColor);
        }
        return _sharedHaloMaterial;
    }

    private static IEnumerator RemoveHaloAfterDelay(GameObject halo, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (halo != null)
        {
            Destroy(halo);
        }
    }

    private IEnumerator FadeOutAndDestroy(GameObject halo, float totalDuration, float fadeTime)
    {
        float clampedFade = Mathf.Clamp(fadeTime, 0f, totalDuration);
        float holdTime = Mathf.Max(0f, totalDuration - clampedFade);

        if (holdTime > 0f)
        {
            yield return new WaitForSeconds(holdTime);
        }

        if (halo == null)
        {
            yield break;
        }

        MeshRenderer mr = halo.GetComponent<MeshRenderer>();
        SpriteRenderer sr = halo.GetComponent<SpriteRenderer>();
        MaterialPropertyBlock block = mr != null ? new MaterialPropertyBlock() : null;

        float elapsed = 0f;
        while (elapsed < clampedFade && halo != null)
        {
            elapsed += Time.deltaTime;
            float t = clampedFade > 0f ? Mathf.Clamp01(elapsed / clampedFade) : 1f;
            float currentAlpha = Mathf.Lerp(haloAlpha, 0f, t);

            Color c = haloColor;
            c.a = currentAlpha;

            if (mr != null && block != null)
            {
                mr.GetPropertyBlock(block);
                if (mr.sharedMaterial != null && mr.sharedMaterial.HasProperty(BaseColorPropId))
                {
                    block.SetColor(BaseColorPropId, c);
                }
                if (mr.sharedMaterial != null && mr.sharedMaterial.HasProperty(ColorPropId))
                {
                    block.SetColor(ColorPropId, c);
                }
                mr.SetPropertyBlock(block);
            }

            if (sr != null)
            {
                sr.color = c;
            }

            yield return null;
        }

        if (halo != null)
        {
            Destroy(halo);
        }
    }

    private void OnDestroy()
    {
        if (_sharedHaloMaterial != null)
        {
            Destroy(_sharedHaloMaterial);
            _sharedHaloMaterial = null;
        }
    }
}