#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPSKit.EditorTools
{
    /// <summary>Builds and captures a single liquid hit at three ages, using the runtime blood system.</summary>
    public static class FPSKitBloodSplashTest
    {
        static BloodLibrary _library;
        static Camera _camera;
        static bool _blood;
        static float _captureDelta, _start;
        static double _realStart;
        static int _step, _lastFrame;
        static string _returnScene;

        public static void Run()
        {
            _returnScene = EditorSceneManager.GetActiveScene().path;
            _library = FPSKitGore.GetOrCreateLibrary();
            if (_library.liquidPrefab == null) throw new Exception("Liquid splash prefab missing");
            _blood = GameSettings.Blood;
            _captureDelta = Time.captureDeltaTime;
            _step = 0;
            _lastFrame = -1;
            _realStart = EditorApplication.timeSinceStartup;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Splash floor";
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Splash wall";
            wall.transform.position = new Vector3(0f, 1.3f, 0.7f);
            wall.transform.localScale = new Vector3(4f, 2.6f, 0.1f);
            var light = new GameObject("Splash light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            _camera = new GameObject("Splash camera").AddComponent<Camera>();
            _camera.tag = "MainCamera";
            _camera.transform.position = new Vector3(0.15f, 1.3f, -1.25f);
            _camera.transform.LookAt(new Vector3(0f, 1.2f, 0f));
            _camera.fieldOfView = 42f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            FPSKitPlayMode.SuspendStartScene();
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _realStart > 600) throw new Exception("Splash preview timeout");
                if (!EditorApplication.isPlaying)
                {
                    if (_step == 0) { _step = 1; EditorApplication.EnterPlaymode(); }
                    return;
                }
                if (_lastFrame == Time.frameCount) return;
                _lastFrame = Time.frameCount;
                Time.captureDeltaTime = 1f / 60f;
                GameSettings.Blood = true;
                if (_step == 1)
                {
                    BloodFX.Hit(_library, new Vector3(0f, 1.2f, 0f), Vector3.back, Vector3.forward, 0.8f);
                    _start = Time.time;
                    _step = 2;
                    return;
                }
                float age = Time.time - _start;
                if (_step == 2 && age >= 0.033f)
                {
                    var liquid = Object.FindObjectsByType<ParticleSystem>();
                    bool emitted = false;
                    foreach (var system in liquid)
                        if (system.name.StartsWith("BloodLiquid") && system.particleCount >= 3) emitted = true;
                    if (!emitted) throw new Exception("Multiple liquid sheets did not emit");
                    Capture("01_sheet");
                    _step = 3;
                }
                else if (_step == 3 && age >= 0.1f) { Capture("02_breakup"); _step = 4; }
                else if (_step == 4 && age >= 0.35f)
                {
                    foreach (var system in Object.FindObjectsByType<ParticleSystem>())
                        if (system.name.StartsWith("BloodLiquid") && system.particleCount > 0)
                            throw new Exception("Liquid sheet did not expire after breakup");
                    Capture("03_droplets");
                    Finish(null);
                }
            }
            catch (Exception error) { Finish(error); }
        }

        static void Capture(string name)
        {
            Directory.CreateDirectory("Build/BloodSplash");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                FairgroundShots.Capture(_camera, "Build/BloodSplash/" + name + ".png", 960, 720);
            Debug.Log("[BloodSplashTest] captured " + name);
        }

        static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            GameSettings.Blood = _blood;
            Time.captureDeltaTime = _captureDelta;
            if (error == null) Debug.Log("[BloodSplashTest] liquid emission and preview passed");
            else Debug.LogException(error);
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () =>
            {
                FPSKitPlayMode.RestoreStartScene();
                if (!string.IsNullOrEmpty(_returnScene)) EditorSceneManager.OpenScene(_returnScene);
                FPSKitBatch.Exit(error == null ? 0 : 1);
            };
        }
    }
}
#endif
