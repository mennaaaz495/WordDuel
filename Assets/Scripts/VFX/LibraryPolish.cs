using System.Collections.Generic;
using UnityEngine;

public sealed partial class TableAnimator
{
    readonly List<(ParticleSystem system, float rate)> ambientParticles = new();
    Transform libraryRunes;
    readonly Transform[] pillars = new Transform[4];
    readonly List<(Transform transform, float phase)> flames = new();
    readonly Material[] pillarMaterials = new Material[4];
    Material flameMaterial, haloMaterial, runeMaterial, shaftMaterial;
    Mesh softQuad;
    DuelVisuals Visuals => duel.Visuals;
    bool Gentle => Visuals.ReduceMotion;

    void AddLibraryPolish(Transform book)
    {
        softQuad = new Mesh { name = "Library soft quad" };
        softQuad.vertices = new[] { new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),
            new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0) };
        softQuad.uv = new[] { Vector2.zero,Vector2.right,Vector2.one,Vector2.up };
        softQuad.colors = new[] { Color.white,Color.white,Color.white,Color.white };
        softQuad.triangles = new[] { 0,1,2,0,2,3 };
        Material SoftColor(Color color)
        {
            var material = new Material(soft);
            material.SetColor("_Color", color);
            return material;
        }
        flameMaterial = SoftColor(new Color(2.1f,1.1f,.28f,.87f));
        haloMaterial = SoftColor(new Color(1.4f,.62f,.18f,.25f));
        runeMaterial = SoftColor(new Color(1.55f,.87f,.25f,.56f));
        shaftMaterial = SoftColor(new Color(.64f,.73f,1.04f,.11f));
        foreach (var candle in candles) {
            var light = candle.light;
            var flame = Quad("Candle flame", transform, light.transform.position - Vector3.up * .105f,
                new Vector3(.087f,.17f,1), flameMaterial);
            flame.rotation = cam.transform.rotation;
            flames.Add((flame,flame.position.x));
            var halo = Quad("Candle glow", transform, flame.position, new Vector3(.43f,.43f,1), haloMaterial);
            halo.rotation = flame.rotation;
        }
        foreach (var item in FindObjectsByType<Transform>(FindObjectsSortMode.None)) {
            if (item.name != "Moonlit arch") continue;
            for (int i = -1; i <= 1; i++) {
                var shaft = Quad("Moonlight shaft", transform, item.position + new Vector3(i*.23f,-.62f,.48f),
                    new Vector3(.23f,3.1f,1), shaftMaterial);
                shaft.rotation = cam.transform.rotation * Quaternion.Euler(0,0,21 + i * 5);
            }
            break;
        }
        if (book) {
            var bounds = BoundsOf(book);
            libraryRunes = new GameObject("Book rune circle").transform;
            libraryRunes.SetParent(transform);
            libraryRunes.position = new Vector3(bounds.center.x,bounds.max.y+.018f,bounds.center.z);
            float radius = Mathf.Max(bounds.extents.x,bounds.extents.z) * 1.09f;
            for (int i = 0; i < 12; i++) {
                float angle = i * Mathf.PI / 6;
                Vector3 position = libraryRunes.position + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * radius;
                var mark = Quad("Rune", libraryRunes, position, new Vector3(.045f,.13f,1), runeMaterial);
                mark.rotation = Quaternion.Euler(90, i * 30, 0);
                var cross = Quad("Rune branch", mark, position, new Vector3(.9f,.65f,1), runeMaterial);
                cross.localRotation = Quaternion.Euler(0,0,63);
            }
        }
        for (int i = 0; i < pillars.Length; i++) {
            pillarMaterials[i] = SoftColor(Color.clear);
            pillars[i] = new GameObject(i % 2 == 0 ? "Winning zone pillar" : "Penalty zone pillar").transform;
            pillars[i].SetParent(transform);
            pillars[i].position = bases[i] + Vector3.up * .63f;
            for (int j = 0; j < 3; j++) {
                var side = Quad("Pillar light", pillars[i], pillars[i].position, new Vector3(.46f,1.45f,1), pillarMaterials[i]);
                side.rotation = Quaternion.Euler(0,60*j,0);
            }
            pillars[i].gameObject.SetActive(false);
        }
        Visuals.Changed += ApplyParticleQuality;
        ApplyParticleQuality();
    }

    Transform Quad(string label, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshFilter>().sharedMesh = softQuad;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    void ApplyParticleQuality()
    {
        foreach (var (system, rate) in ambientParticles) {
            var emission = system.emission;
            emission.rateOverTime = rate * Visuals.Density;
        }
        trail.emitting = false;
        trail.Clear();
    }

    void UpdateLibraryPolish(float now)
    {
        if (libraryRunes && !Gentle) libraryRunes.localRotation = Quaternion.Euler(0,now * 6,0);
        foreach (var flame in flames) {
            float flutter = Gentle ? 1 : .90f + .20f * Mathf.PerlinNoise(now * 4, flame.phase);
            flame.transform.localScale = new Vector3(.087f * flutter,.17f * flutter,1);
        }
    }

    void UpdatePillar(int index, float power)
    {
        var pillar = pillars[index];
        pillar.gameObject.SetActive(power > 0 && !Gentle);
        if (!pillar.gameObject.activeSelf) return;
        var c = beams[index].color * 1.6f;
        c.a = power * .33f;
        pillarMaterials[index].SetColor("_Color", c);
    }

    void DisposeLibraryPolish()
    {
        Visuals.Changed -= ApplyParticleQuality;
        Destroy(softQuad);
        Destroy(flameMaterial);
        Destroy(haloMaterial);
        Destroy(runeMaterial);
        Destroy(shaftMaterial);
        foreach (var material in pillarMaterials) Destroy(material);
    }
}

