using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JumpBit.EditorTools
{
    /// <summary>게임 장면과 프로젝트 설정을 만든다. 장면에 손으로 고친 내용은 덮어쓴다.</summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";

        [MenuItem("JumpBit/게임 장면 다시 만들기")]
        static void RunFromMenu()
        {
            if (EditorUtility.DisplayDialog("JumpBit", "Game 장면을 새로 만듭니다. 장면에서 고친 내용은 사라집니다.", "만들기", "취소"))
                Run();
        }

        /// <summary>시험용 곡을 만들고 지연 없이 바로 재생되게 불러오기 설정을 맞춘다.</summary>
        public static void GenerateSongs()
        {
            TestSongGenerator.GenerateAll();
            foreach (string name in TestSongGenerator.Names)
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(TestSongGenerator.PathOf(name));
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }

        public static void Run()
        {
            GenerateSongs();

            PlayerSettings.companyName = "JumpBit";
            PlayerSettings.productName = "JumpBit";
            PlayerSettings.runInBackground = true; // 다른 창을 눌러도 음악과 판정이 멈추지 않게 한다.

            // 소리 지연을 줄인다.
            var audio = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            audio.FindProperty("m_DSPBufferSize").intValue = 512;
            audio.FindProperty("m_RequestedDSPBufferSize").intValue = 512;
            audio.ApplyModifiedPropertiesWithoutUndo();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0, 0, -10);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black; // 프로젝터는 검은색을 비추지 않는다.

            var game = new GameObject("Game");
            var music = game.AddComponent<AudioSource>();
            music.playOnAwake = false;
            var input = game.AddComponent<KeypadInput>();
            game.AddComponent<GameController>().Configure(music, input, camera);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            AssetDatabase.SaveAssets();
        }
    }
}
