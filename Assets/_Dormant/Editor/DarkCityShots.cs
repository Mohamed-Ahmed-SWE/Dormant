using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>Dev tool: opens the Dark City and renders camera shots to the scratch folder, so the look can be checked without play mode.</summary>
    public static class DarkCityShots
    {
        const string Out = "C:/Users/Mohamed/AppData/Local/Temp/claude/s/705305046896/scratchpad/city_";

        public static void BuildLinkShoot()
        {
            DarkCityBuilder.Build();
            DarkCityBuilder.LinkShoreExit();
            Run();
        }

        public static void Creatures()
        {
            CreatureModelSetup.Run();
            EditorSceneManager.OpenScene("Assets/_Dormant/Scenes/DarkCity.unity");
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = false;
            var types = new[] { Dormant.Enemies.EnemyType.BellHound, Dormant.Enemies.EnemyType.DrownedAcolyte, Dormant.Enemies.EnemyType.CarapaceScavenger };
            var ranks = new[] { Dormant.Enemies.EnemyRank.Normal, Dormant.Enemies.EnemyRank.Awakened };
            float baseZ = -95f;
            var t = Terrain.activeTerrain;
            for (int r = 0; r < 2; r++)
                for (int i = 0; i < 3; i++)
                {
                    var pos = new Vector3(-3.6f + i * 3.6f, 0f, baseZ + r * 4.2f);
                    pos.y = t.SampleHeight(pos) + t.transform.position.y;
                    var e = Dormant.Enemies.CreatureVisuals.CreateEnemy(types[i], ranks[r], pos, 180f, 0f, null);
                    foreach (var a in e.GetComponentsInChildren<Animator>()) { a.Play(r == 0 ? "Idle" : "Walk", 0, 0.3f); a.Update(0.01f); }
                    Debug.Log("[Creatures] " + e.name + " models=" + e.GetComponentsInChildren<Renderer>().Length);
                }
            var cam = new GameObject("shotcam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox; cam.fieldOfView = 42f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 600f;
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            Shot(cam, rt, "creatures", new Vector3(0f, 2.2f, baseZ + 10.5f), new Vector3(0f, 0.7f, baseZ + 2.2f));
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Dormant/Scenes/DarkCity.unity");
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = false;
            var terr = Terrain.activeTerrain;
            if (terr == null) Debug.Log("[DarkCityShots] NO TERRAIN");
            else
            {
                var td = terr.terrainData;
                Debug.Log($"[DarkCityShots] terrain layers={td.terrainLayers.Length} alphaTex={td.alphamapTextureCount} res={td.alphamapResolution} mat={(terr.materialTemplate != null ? terr.materialTemplate.name : "default")} size={td.size}");
                for (int i = 0; i < td.terrainLayers.Length; i++) Debug.Log($"[DarkCityShots] layer {i} diffuse={(td.terrainLayers[i] != null && td.terrainLayers[i].diffuseTexture != null ? td.terrainLayers[i].diffuseTexture.name : "NULL")}");
                var a = td.GetAlphamaps(500, 100, 1, 1);
                Debug.Log($"[DarkCityShots] alpha sample street: {a[0,0,0]:F2} {a[0,0,1]:F2} {a[0,0,2]:F2} {a[0,0,3]:F2}; height at 0,0 = {terr.SampleHeight(new Vector3(0,0,-118))}");
            }
            var cam = new GameObject("shotcam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox; cam.fieldOfView = 62f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 600f;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            Shot(cam, rt, "arrival", new Vector3(0, 2.0f, -126f), new Vector3(0, 6f, -40f));
            Shot(cam, rt, "street", new Vector3(0, 2.0f, -80f), new Vector3(0, 7f, 0f));
            Shot(cam, rt, "oldhouse", new Vector3(2f, 1.8f, -14f), new Vector3(-20f, 2f, -3f));
            Shot(cam, rt, "gate", new Vector3(0, 2.0f, 30f), new Vector3(0, 8f, 80f));
            Shot(cam, rt, "square", new Vector3(0, 2.2f, 100f), new Vector3(0, 8f, 160f));
            Shot(cam, rt, "cathedral", new Vector3(0, 2.2f, 150f), new Vector3(0, 11f, 190f));
            // preview-only: show the hidden Slave and spawn the guardian (the scene is not saved)
            var slave = GameObject.Find("Slave_OldHouse");
            if (slave != null) foreach (var r in slave.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            Shot(cam, rt, "slave", new Vector3(-9f, 1.7f, -3f), new Vector3(-17.5f, 1.2f, -3f));
            var gy = Terrain.activeTerrain.SampleHeight(new Vector3(0, 0, 150f)) + Terrain.activeTerrain.transform.position.y;
            var boss = Dormant.Enemies.CreatureVisuals.CreateEnemy(Dormant.Enemies.EnemyType.PaleWarden, Dormant.Enemies.EnemyRank.Awakened, new Vector3(0, gy, 150f), 180f, 3f, null);
            boss.transform.localScale *= 1.9f;
            Dormant.World.BoundSovereignLook.Apply(boss);
            Shot(cam, rt, "boss", new Vector3(0f, 2.4f, 128f), new Vector3(0f, 3.4f, 150f));
            Shot(cam, rt, "ground", new Vector3(3f, 1.6f, -100f), new Vector3(3f, 0f, -92f));
            Shot(cam, rt, "aerial", new Vector3(-90f, 70f, -150f), new Vector3(0, 0f, 60f));
        }

        static void Shot(Camera cam, RenderTexture rt, string name, Vector3 pos, Vector3 look)
        {
            var t = Terrain.activeTerrain;
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Out + name + ".png", tex.EncodeToPNG());
            RenderTexture.active = prev;
            Debug.Log("[DarkCityShots] " + name);
        }
    }
}
