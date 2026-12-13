using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Vesper.EditorEnemies;
using Vesper.Graybox;
using Vesper.Level;
using Vesper.Notes;

namespace Vesper.EditorNotes
{
    internal static class NoteBuilder
    {
        public const string DataFolder = GrayboxKit.DataFolder + "/Notes";
        public const string PrefabPath = MutantPrefabBuilder.PrefabFolder + "/Note.prefab";
        public const string RootName = "Notes";
        public const string MarkName = "Mark";
        public const string StrokeName = "Stroke";
        public const string CrossName = "Cross";

        private enum Mount
        {
            Flat,
            Wall,
            Chalk
        }

        private struct Entry
        {
            public string id;
            public string title;
            public string scene;
            public string marker;
            public int index;
            public string body;
            public Mount mount;
            public System.Func<Transform, Pose> pose;
            public float blood;
            public string[] laps;
            public bool post;
            public bool stand;
            public float scale;
            public int strokes;
            public bool crossed;
        }

        private const float WallGap = 0.004f;
        private const float ChalkGap = 0.012f;
        private const float StationWallLateral = MetroGraybox.InnerHalfWidth - 0.02f;
        private const float StationEdgeInset = 0.13f;
        private const float StationNoteHeight = 0.75f;
        private const float PostDepth = 0.08f;
        private const float TrackPostS = 18f;
        private const float TrackSideLateral = 1.85f;
        private const float TrackSideHeight = 1.45f;
        private const float StandDepth = 4.5f;
        private const float ChalkHeight = 1.45f;
        private const float PaperWidth = 0.21f;
        private const float PaperHeight = 0.297f;
        private const float FaceScale = 0.0002f;
        private static readonly Vector2 ChalkSize = new Vector2(2.4f, 0.9f);
        private static readonly Color Ink = new Color(0.1f, 0.1f, 0.14f, 0.92f);
        private static readonly Color ChalkColor = new Color(0.66f, 0.66f, 0.62f, 0.9f);
        private static readonly Color LampColor = new Color(1f, 0.72f, 0.45f);

        private static LevelLayout layout;

        private static readonly Entry[] Entries =
        {
            new Entry
            {
                id = "Note_Forest_Track", scene = ForestGraybox.SceneName, mount = Mount.Wall, stand = true, scale = 1.5f,
                pose = _ => TrackSide(TrackPostS, 1f),
                body = "\u0414\u043e \u0412\u0415\u0421\u041f\u0415\u0420\u0410 \u043f\u043e \u0440\u0435\u043b\u044c\u0441\u0430\u043c \u043d\u0430 \u0441\u0435\u0432\u0435\u0440. \u0417\u0430 \u0441\u0442\u0430\u043d\u0446\u0438\u0435\u0439 \u0438\u0449\u0438 \u043e\u0433\u043d\u0438 \u0443 \u0432\u043e\u0440\u043e\u0442. \u0422\u0430\u043c \u0434\u0435\u0436\u0443\u0440\u043d\u044b\u0439. \u0415\u0441\u043b\u0438 \u043d\u0430 \u0440\u0430\u0446\u0438\u044e \u043d\u0435 \u043e\u0442\u0432\u0435\u0442\u044f\u0442, \u0441\u0442\u0443\u0447\u0438 \u0432 \u0431\u0443\u0434\u043a\u0443 \u0443 \u0432\u0445\u043e\u0434\u0430. \u041d\u043e\u0447\u044c\u044e \u0441 \u043f\u0443\u0442\u0435\u0439 \u043d\u0435 \u0441\u0445\u043e\u0434\u0438."
            },
            new Entry
            {
                id = "Note_Forest_HutDoor", title = "Утро", scene = ForestGraybox.SceneName, marker = "Marker_HutDoorNote", mount = Mount.Wall, scale = 2f, strokes = 2,
                body = "\u0412\u0441\u044e \u043d\u043e\u0447\u044c \u0435\u0433\u043e \u0442\u0440\u044f\u0441\u043b\u043e. \u041d\u0430\u043a\u0440\u044b\u043b \u0441\u0432\u043e\u0435\u0439 \u043a\u0443\u0440\u0442\u043a\u043e\u0439. \u041f\u043e\u0434 \u0443\u0442\u0440\u043e \u043f\u043e\u043f\u0440\u043e\u0441\u0438\u043b \u043e\u0442\u0432\u0435\u0440\u043d\u0443\u0442\u044c \u0444\u043e\u043d\u0430\u0440\u044c. \u0413\u043e\u0432\u043e\u0440\u0438\u0442, \u0437\u0430\u043a\u0440\u044b\u0432\u0430\u0435\u0442 \u0433\u043b\u0430\u0437\u0430, \u0430 \u0435\u043c\u0443 \u0432\u0441\u0451 \u0440\u0430\u0432\u043d\u043e \u0441\u0432\u0435\u0442\u043b\u043e. \u041f\u043e\u043e\u0431\u0435\u0449\u0430\u043b, \u0447\u0442\u043e \u043d\u0430 \u0431\u0430\u0437\u0435 \u0435\u0433\u043e \u043e\u0441\u043c\u043e\u0442\u0440\u044f\u0442. \u0421\u0430\u043c \u043d\u0435 \u0437\u043d\u0430\u044e, \u043a\u0442\u043e \u0442\u0430\u043c \u0442\u0435\u043f\u0435\u0440\u044c \u043e\u0441\u0442\u0430\u043b\u0441\u044f."
            },
            new Entry
            {
                id = "Note_Forest_HutInside", title = "Три дня", scene = ForestGraybox.SceneName, marker = "Marker_HutNote",
                body = "\u041f\u043e\u043f\u0440\u043e\u0441\u0438\u043b \u0435\u0433\u043e \u043f\u043e\u0434\u0435\u0440\u0436\u0430\u0442\u044c \u0444\u043e\u043d\u0430\u0440\u044c, \u043f\u043e\u043a\u0430 \u043c\u0435\u043d\u044f\u044e \u0431\u0438\u043d\u0442. \u0424\u043e\u043d\u0430\u0440\u044c \u0432\u044b\u043f\u0430\u043b. \u041e\u043d \u043f\u043e\u0441\u043c\u043e\u0442\u0440\u0435\u043b \u043d\u0430 \u043f\u043e\u043b \u0438 \u0441\u043f\u0440\u043e\u0441\u0438\u043b, \u043f\u043e\u0447\u0435\u043c\u0443 \u044f \u0432\u044b\u043a\u043b\u044e\u0447\u0438\u043b \u0441\u0432\u0435\u0442. \u0417\u0430\u043c\u043e\u0442\u0430\u043b \u0440\u0443\u043a\u0443 \u043f\u043e\u0442\u0443\u0436\u0435. \u041a\u043b\u044e\u0447 \u0438 \u0444\u043e\u043d\u0430\u0440\u044c \u0442\u0435\u043f\u0435\u0440\u044c \u0443 \u043c\u0435\u043d\u044f."
            },
            new Entry
            {
                id = "Note_Forest_House2", title = "…те туда", scene = ForestGraybox.SceneName, marker = "Marker_House2Note", blood = 0.5f,
                body = "\u2026\u043f\u0440\u0438\u0448\u043b\u0438 \u043d\u043e\u0447\u044c\u044e. \u0412\u0442\u0440\u043e\u0451\u043c. \u0414\u0435\u0436\u0443\u0440\u043d\u044b\u0439 \u043e\u0442\u043a\u0440\u044b\u043b \u043d\u0430\u043c \u0432\u043e\u0440\u043e\u0442\u0430, \u0430 \u0447\u0435\u0440\u0435\u0437 \u0447\u0430\u0441 \u0432\u0435\u043b\u0435\u043b \u043d\u0438\u043a\u043e\u0433\u043e \u0431\u043e\u043b\u044c\u0448\u0435 \u043d\u0435 \u0432\u043f\u0443\u0441\u043a\u0430\u0442\u044c. \u0415\u0441\u043b\u0438 \u043a\u0442\u043e \u0447\u0438\u0442\u0430\u0435\u0442 \u2014 \u043d\u0435 \u2026\u0442\u0435 \u0442\u0443\u0434\u0430. \u041e\u0433\u043d\u0438 \u0435\u0449\u0451 \u0433\u043e\u0440\u044f\u0442, \u043d\u043e\u2026"
            },
            new Entry
            {
                id = "Note_Forest_SwampPost", title = "Восемь", scene = ForestGraybox.SceneName, mount = Mount.Wall, stand = true, scale = 1.5f, strokes = 2,
                pose = _ => TrackSide(ForestFeatures.SwampStopS - 5f, -1f),
                body = "\u0420\u044e\u043a\u0437\u0430\u043a \u0443\u0442\u043e\u043f\u0438\u043b\u0438. \u041f\u0430\u0442\u0440\u043e\u043d\u043e\u0432 \u043d\u0430 \u0434\u0432\u043e\u0438\u0445 \u2014 \u0432\u043e\u0441\u0435\u043c\u044c. \u041e\u043d \u043f\u043e\u043f\u0440\u043e\u0441\u0438\u043b \u043e\u0441\u0442\u0430\u0432\u0438\u0442\u044c \u0435\u043c\u0443 \u043e\u0434\u0438\u043d, \u0435\u0441\u043b\u0438 \u0440\u0443\u043a\u0430 \u0441\u043e\u0432\u0441\u0435\u043c \u043e\u0442\u043a\u0430\u0436\u0435\u0442. \u042f \u043f\u0435\u0440\u0435\u0441\u0447\u0438\u0442\u0430\u043b \u0438\u0445 \u0435\u0449\u0451 \u0440\u0430\u0437, \u0431\u0443\u0434\u0442\u043e \u043c\u043e\u0433 \u043d\u0430\u0439\u0442\u0438 \u0434\u0435\u0432\u044f\u0442\u044b\u0439, \u0438 \u0443\u0431\u0440\u0430\u043b \u0432 \u043a\u0430\u0440\u043c\u0430\u043d."
            },
            new Entry
            {
                id = "Note_Forest_Swamp", title = "Бинт", scene = ForestGraybox.SceneName, marker = "Marker_SwampNote", strokes = 2,
                body = "\u041f\u0435\u0440\u0435\u0432\u044f\u0437\u0430\u043b \u0435\u043c\u0443 \u0440\u0443\u043a\u0443 \u043d\u0430 \u0441\u0443\u0445\u043e\u043c \u043c\u0435\u0441\u0442\u0435. \u041f\u043e\u0434 \u0431\u0438\u043d\u0442\u043e\u043c \u0447\u0435\u0440\u043d\u0435\u0435\u0442 \u0443\u0436\u0435 \u0432\u044b\u0448\u0435 \u0437\u0430\u043f\u044f\u0441\u0442\u044c\u044f. \u041e\u043d \u0441\u043c\u0435\u0451\u0442\u0441\u044f: \u0446\u0430\u0440\u0430\u043f\u0438\u043d\u0430. \u042f \u0442\u043e\u0436\u0435 \u0441\u043c\u0435\u044e\u0441\u044c. \u041f\u043e\u0442\u043e\u043c \u043e\u043d \u0441\u043f\u0440\u043e\u0441\u0438\u043b, \u043f\u043e\u0447\u0435\u043c\u0443 \u044f \u043f\u0435\u0440\u0435\u0432\u044f\u0437\u044b\u0432\u0430\u044e \u043b\u0435\u0432\u0443\u044e \u0440\u0443\u043a\u0443. \u042f \u043f\u0435\u0440\u0435\u0432\u044f\u0437\u044b\u0432\u0430\u043b \u043f\u0440\u0430\u0432\u0443\u044e."
            },
            new Entry
            {
                id = "Note_Metro_Chalk", scene = MetroGraybox.SceneName, mount = Mount.Chalk, strokes = 2, crossed = true,
                pose = _ => LeftWall(layout.Evaluate(layout.metro, layout.metroStationStart - 15f)),
                body = "\u0423 \u043f\u043b\u0430\u0442\u0444\u043e\u0440\u043c\u044b \u043d\u0430\u0441 \u043e\u0441\u0442\u0430\u043b\u043e\u0441\u044c \u0434\u0432\u043e\u0435. \u0415\u0433\u043e \u0443\u043a\u0443\u0441\u0438\u043b\u0438, \u043a\u043e\u0433\u0434\u0430 \u043e\u043d \u043f\u044b\u0442\u0430\u043b\u0441\u044f \u0432\u044b\u0442\u0430\u0449\u0438\u0442\u044c \u0442\u0440\u0435\u0442\u044c\u0435\u0433\u043e. \u0415\u0441\u043b\u0438 \u043d\u0430\u0439\u0434\u0451\u0442\u0435 \u0435\u0433\u043e, \u0441\u043a\u0430\u0436\u0438\u0442\u0435, \u0447\u0442\u043e \u043c\u044b \u0436\u0434\u0430\u043b\u0438, \u043f\u043e\u043a\u0430 \u043e\u043d \u043e\u0442\u0432\u0435\u0447\u0430\u043b."
            },
            new Entry
            {
                id = "Note_Metro_Order", title = "Распоряжение по базе", scene = MetroGraybox.SceneName, marker = "Marker_Note", mount = Mount.Wall, pose = StationEdge, post = true,
                scale = 1.3f,
                body = "\u041f\u0440\u0438 \u043f\u0440\u043e\u0440\u044b\u0432\u0435 \u0432\u044b\u0445\u043e\u0434\u0438\u0442\u044c \u0447\u0435\u0440\u0435\u0437 \u0441\u0442\u0430\u043d\u0446\u0438\u044e \u0432 \u043b\u0435\u0441. \u041f\u0435\u0440\u0435\u0434 \u0443\u0445\u043e\u0434\u043e\u043c \u043f\u0440\u043e\u0432\u0435\u0440\u0438\u0442\u044c \u043f\u043b\u0430\u0442\u0444\u043e\u0440\u043c\u0443 \u0438 \u0441\u043b\u0443\u0436\u0435\u0431\u043d\u044b\u0439 \u043f\u0440\u043e\u0445\u043e\u0434. \u041f\u043e\u0441\u043b\u0435\u0434\u043d\u0435\u043c\u0443 \u0434\u0435\u0436\u0443\u0440\u043d\u043e\u043c\u0443 \u043e\u0441\u0442\u0430\u0432\u0438\u0442\u044c \u043f\u0443\u0442\u0435\u0432\u044b\u0435 \u043e\u0433\u043d\u0438 \u0432\u043a\u043b\u044e\u0447\u0451\u043d\u043d\u044b\u043c\u0438. \u041d\u0430 \u0440\u0430\u0446\u0438\u044e \u0431\u043e\u043b\u044c\u0448\u0435 \u043d\u0435 \u0440\u0430\u0441\u0441\u0447\u0438\u0442\u044b\u0432\u0430\u0442\u044c."
            },
            new Entry
            {
                id = "Note_Metro_Third", title = "Ребятам", scene = MetroGraybox.SceneName, marker = "Marker_Body", pose = NearBody,
                body = "\u0415\u0441\u043b\u0438 \u0440\u0430\u0437\u043e\u0439\u0434\u0451\u043c\u0441\u044f \u0432 \u0442\u0435\u043c\u043d\u043e\u0442\u0435, \u0436\u0434\u0443 \u0443 \u0434\u0440\u0435\u0437\u0438\u043d\u044b. \u041a\u043b\u044e\u0447 \u0443 \u043c\u0435\u043d\u044f. \u0412 \u044d\u0442\u043e\u0442 \u0440\u0430\u0437 \u0442\u043e\u0447\u043d\u043e \u0443 \u043c\u0435\u043d\u044f. \u0415\u0441\u043b\u0438 \u043d\u0435 \u043e\u0442\u0432\u0435\u0447\u0443 \u0441 \u043f\u043b\u0430\u0442\u0444\u043e\u0440\u043c\u044b, \u043a \u043a\u0440\u0430\u044e \u043d\u0435 \u043f\u043e\u0434\u0445\u043e\u0434\u0438\u0442\u0435. \u0423\u0445\u043e\u0434\u0438\u0442\u0435 \u0441\u0440\u0430\u0437\u0443, \u043a\u0430\u043a \u0437\u0430\u0432\u0435\u0434\u0451\u0442\u0435\u0441\u044c."
            },
            new Entry
            {
                id = "Note_Metro_Loop", scene = MetroGraybox.SceneName, marker = "Marker_LoopStart", mount = Mount.Wall, pose = LoopWall, blood = 1f,
                laps = new[] { "Ты здесь уже был.", "Ты здесь уже был. Не останавливайся.", "Не засыпай." }
            },
            new Entry
            {
                id = "Note_Base_Gates", scene = BaseGraybox.SceneName, mount = Mount.Chalk, strokes = 3,
                pose = _ => LeftWall(layout.Evaluate(layout.baseTrack, 5f)),
                body = "\u0423\u0445\u043e\u0434\u0438\u043c \u0432\u0442\u0440\u043e\u0451\u043c. \u041f\u043e \u043f\u0443\u0442\u044f\u043c, \u0447\u0435\u0440\u0435\u0437 \u043c\u0435\u0442\u0440\u043e. \u0415\u0441\u043b\u0438 \u043a\u0442\u043e \u043e\u0441\u0442\u0430\u043d\u0435\u0442\u0441\u044f \u043d\u0430 \u0431\u0430\u0437\u0435, \u043e\u0433\u043d\u0438 \u043d\u0435 \u0433\u0430\u0441\u0438\u0442\u0435. \u041f\u043e \u043d\u0438\u043c \u043d\u0430\u0439\u0434\u0451\u043c \u0434\u043e\u0440\u043e\u0433\u0443 \u043e\u0431\u0440\u0430\u0442\u043d\u043e."
            },
            new Entry
            {
                id = "Note_Base_Shift", title = "Смена", scene = BaseGraybox.SceneName, mount = Mount.Wall, scale = 1.25f, pose = BaseCorridor,
                body = "\u0427\u0435\u0442\u0432\u0451\u0440\u0442\u0430\u044f \u0441\u043c\u0435\u043d\u0430. \u0421 \u0441\u0435\u0432\u0435\u0440\u0430 \u043f\u0440\u0438\u0448\u043b\u0438 \u0435\u0449\u0451 \u0434\u0432\u043e\u0435, \u043f\u043e\u043f\u0440\u043e\u0441\u0438\u043b\u0438 \u0435\u0434\u044b \u0438 \u043c\u0435\u0441\u0442\u043e \u0434\u043e \u0443\u0442\u0440\u0430. \u041e\u0434\u0438\u043d \u0432\u0441\u0451 \u043f\u0440\u044f\u0442\u0430\u043b \u043f\u0440\u0430\u0432\u0443\u044e \u0440\u0443\u043a\u0443 \u043f\u043e\u0434 \u043a\u0443\u0440\u0442\u043a\u043e\u0439. \u0421\u043a\u0430\u0437\u0430\u043b, \u0447\u0442\u043e \u043e\u0431\u0436\u0451\u0433\u0441\u044f \u0443 \u043f\u0435\u0447\u043a\u0438. \u041e\u0442\u0432\u0435\u043b\u0438 \u0438\u0445 \u0432 \u0432\u043e\u0441\u0442\u043e\u0447\u043d\u044b\u0439 \u0431\u043b\u043e\u043a. \u0423\u0442\u0440\u043e\u043c \u0437\u0430\u0439\u0434\u0443 \u043f\u0440\u043e\u0432\u0435\u0440\u0438\u0442\u044c."
            },
            new Entry
            {
                id = "Note_Base_Journal", title = "Журнал. Ночь прорыва", scene = BaseGraybox.SceneName, marker = "Marker_Note", index = 1,
                body = "\u0412\u0435\u0441\u043f\u0435\u0440. \u0416\u0443\u0440\u043d\u0430\u043b \u0434\u0435\u0436\u0443\u0440\u043d\u043e\u0433\u043e. \u0417\u0430\u043f\u0438\u0441\u044b\u0432\u0430\u044e \u043d\u0430 \u0441\u043b\u0443\u0447\u0430\u0439, \u0435\u0441\u043b\u0438 \u0441\u0432\u044f\u0437\u044c \u043e\u0431\u043e\u0440\u0432\u0451\u0442\u0441\u044f.\n23:40 \u2014 \u041f\u0435\u0440\u0438\u043c\u0435\u0442\u0440 \u043f\u0440\u043e\u0440\u0432\u0430\u043d \u0441\u043e \u0441\u0442\u043e\u0440\u043e\u043d\u044b \u043f\u0443\u0442\u0435\u0439. \u041b\u044e\u0434\u0435\u0439 \u043e\u0442 \u0432\u043e\u0440\u043e\u0442 \u0443\u0432\u0435\u043b\u0438 \u0432\u043d\u0443\u0442\u0440\u044c. \u041a\u0442\u043e \u0441\u043b\u044b\u0448\u0438\u0442, \u043a \u0433\u043b\u0430\u0432\u043d\u043e\u043c\u0443 \u0432\u0445\u043e\u0434\u0443 \u043d\u0435 \u043f\u043e\u0434\u0445\u043e\u0434\u0438\u0442\u0435.\n23:52 \u2014 \u0412\u043e\u0441\u0442\u043e\u0447\u043d\u044b\u0439 \u0431\u043b\u043e\u043a \u043d\u0435 \u043e\u0442\u0432\u0435\u0447\u0430\u0435\u0442. \u042f \u0434\u0432\u0430\u0436\u0434\u044b \u0432\u044b\u0437\u044b\u0432\u0430\u043b \u0438\u0445 \u043f\u043e \u0440\u0430\u0446\u0438\u0438. \u041e\u0442\u0442\u0443\u0434\u0430 \u0431\u043e\u043b\u044c\u0448\u0435 \u043d\u0438\u043a\u0442\u043e \u043d\u0435 \u0432\u044b\u0448\u0435\u043b.\n00:10 \u2014 \u0421\u0442\u0430\u0432\u043b\u044e \u0437\u0430\u043f\u0438\u0441\u044c \u043d\u0430 \u043f\u043e\u0432\u0442\u043e\u0440. \u0415\u0441\u043b\u0438 \u0441\u043b\u044b\u0448\u0438\u0442\u0435 \u043e\u0434\u043d\u043e \u0438 \u0442\u043e \u0436\u0435 \u0432\u0442\u043e\u0440\u043e\u0439 \u0440\u0430\u0437, \u0437\u043d\u0430\u0447\u0438\u0442, \u0443 \u043f\u0435\u0440\u0435\u0434\u0430\u0442\u0447\u0438\u043a\u0430 \u0443\u0436\u0435 \u043d\u0438\u043a\u043e\u0433\u043e \u043d\u0435\u0442.\n\u041a\u0442\u043e \u0443\u0446\u0435\u043b\u0435\u043b, \u0443\u0445\u043e\u0434\u0438\u0442\u0435 \u0447\u0435\u0440\u0435\u0437 \u0441\u0442\u0430\u043d\u0446\u0438\u044e \u0432 \u043b\u0435\u0441. \u0414\u0435\u0440\u0436\u0438\u0442\u0435\u0441\u044c \u043f\u0443\u0442\u0435\u0439, \u043f\u043e\u043a\u0430 \u043d\u0435 \u0443\u0432\u0438\u0434\u0438\u0442\u0435 \u043c\u043e\u0441\u0442. \u0415\u0441\u043b\u0438 \u0440\u044f\u0434\u043e\u043c \u0435\u0441\u0442\u044c \u0440\u0430\u043d\u0435\u043d\u044b\u0435, \u043f\u0440\u043e\u0432\u0435\u0440\u044c\u0442\u0435, \u0447\u0443\u0432\u0441\u0442\u0432\u0443\u044e\u0442 \u043b\u0438 \u043e\u043d\u0438 \u043f\u0430\u043b\u044c\u0446\u044b.\n\u041e\u0433\u043d\u0438 \u043e\u0441\u0442\u0430\u0432\u043b\u044f\u044e. \u0415\u0441\u043b\u0438 \u043a\u0442\u043e-\u0442\u043e \u0441\u0435\u0439\u0447\u0430\u0441 \u0438\u0434\u0451\u0442 \u043a \u0431\u0430\u0437\u0435, \u043f\u0443\u0441\u0442\u044c \u0445\u043e\u0442\u044f \u0431\u044b \u0432\u0438\u0434\u0438\u0442 \u0434\u043e\u0440\u043e\u0433\u0443."
            }
        };

        private static Pose TrackSide(float s, float side)
        {
            var p = layout.Evaluate(layout.forest, s);
            var position = p.position + p.Right * (side * TrackSideLateral) + Vector3.up * TrackSideHeight;
            var normal = (-side * p.Right - 0.45f * p.FlatForward).normalized;
            return new Pose(position, Quaternion.LookRotation(normal));
        }

        private static Pose LeftWall(LevelLayout.TrackPose p)
        {
            var position = p.position - p.Right * (MetroGraybox.InnerHalfWidth - ChalkGap) + Vector3.up * ChalkHeight;
            return new Pose(position, Quaternion.LookRotation(p.Right));
        }

        private static Pose BaseCorridor(Transform marker)
        {
            BaseGraybox.Frame(layout, out var origin, out var rotation);
            var position = origin + rotation * new Vector3(BaseGraybox.CorridorX0, BaseGraybox.InnerFloor + 1.45f, 22.1f);
            return new Pose(position, rotation * Quaternion.LookRotation(Vector3.right));
        }

        private static Pose StationEdge(Transform marker)
        {
            var position = marker.position + marker.forward * StationEdgeInset - marker.right * 13f + Vector3.up * StationNoteHeight;
            return new Pose(position, Quaternion.LookRotation(marker.forward));
        }

        private static void AddPost(Transform parent, string name, Pose pose)
        {
            var normal = pose.rotation * Vector3.forward;
            var height = StationNoteHeight + 0.22f;
            var frame = GrayboxKit.Frame(parent, name, pose.position - Vector3.up * StationNoteHeight, Quaternion.LookRotation(normal)).transform;
            GrayboxKit.Box(frame, "Post", new Vector3(0f, height * 0.5f, -PostDepth * 0.5f), new Vector3(0.36f, height, PostDepth), GrayMat.Wood);
            GrayboxKit.Box(frame, "Foot", new Vector3(0f, 0.03f, -0.2f), new Vector3(0.5f, 0.06f, 0.4f), GrayMat.Wood);
        }

        private static void AddStand(Transform parent, string name, Pose pose, float scale)
        {
            var frame = GrayboxKit.Frame(parent, name, pose.position, pose.rotation).transform;
            var board = new Vector3(PaperWidth * scale + 0.08f, PaperHeight * scale + 0.1f, 0.03f);
            GrayboxKit.Box(frame, "Board", new Vector3(0f, 0.02f, -board.z * 0.5f), board, GrayMat.Wood, false);
            var top = board.y * 0.5f + 0.1f;
            GrayboxKit.Box(frame, "Pole", new Vector3(0f, (top - StandDepth) * 0.5f, -board.z - 0.05f), new Vector3(0.1f, top + StandDepth, 0.1f), GrayMat.Wood, false);
        }

        private static Pose NearBody(Transform marker) =>
            new Pose(marker.position + marker.right * 0.85f + marker.forward * 0.35f, marker.rotation * Quaternion.Euler(0f, 25f, 0f));

        private static Pose LoopWall(Transform marker)
        {
            var floor = -GrayboxTrack.BedDepth;
            var position = marker.position + marker.forward * 12f - marker.right * StationWallLateral + Vector3.up * (floor + 1.5f);
            return new Pose(position, Quaternion.LookRotation(marker.right));
        }

        private static IEnumerable<(string id, string title, string body)> Assets(Entry entry)
        {
            if (entry.laps == null)
            {
                yield return (entry.id, entry.title ?? string.Empty, entry.body);
                yield break;
            }

            for (var i = 0; i < entry.laps.Length; i++)
                yield return ($"{entry.id}_{i + 1}", entry.title ?? string.Empty, entry.laps[i]);
        }

        [MenuItem("Vesper/Notes/Rebuild Notes", priority = 75)]
        private static void RebuildMenu()
        {
            if (!GrayboxKit.PrepareScenes(ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName))
                return;
            RebuildAll();
        }

        public static void RebuildAll()
        {
            layout = GrayboxKit.LoadLayout();
            var prefab = BuildPrefab();
            var data = EnsureData();
            foreach (var sceneName in new[] { ForestGraybox.SceneName, MetroGraybox.SceneName, BaseGraybox.SceneName })
                WithScene(sceneName, scene => Place(scene, prefab, data));
            AssetDatabase.SaveAssets();
        }

        private static Dictionary<string, NoteData> EnsureData()
        {
            GrayboxKit.EnsureFolder(DataFolder);
            var result = new Dictionary<string, NoteData>();
            foreach (var entry in Entries)
            foreach (var (id, title, body) in Assets(entry))
            {
                var path = $"{DataFolder}/{id}.asset";
                var note = AssetDatabase.LoadAssetAtPath<NoteData>(path);
                if (note == null)
                {
                    note = ScriptableObject.CreateInstance<NoteData>();
                    AssetDatabase.CreateAsset(note, path);
                }

                note.title = title;
                note.body = body;
                EditorUtility.SetDirty(note);
                result[id] = note;
            }

            foreach (var guid in AssetDatabase.FindAssets("t:NoteData", new[] { DataFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (result.ContainsKey(name))
                    continue;
                AssetDatabase.DeleteAsset(path);
                Debug.Log($"[Notes] Удалена старая записка {name}");
            }

            return result;
        }

        private static void WithScene(string sceneName, System.Action<Scene> build)
        {
            var path = GrayboxKit.ScenePath(sceneName);
            var scene = SceneManager.GetSceneByPath(path);
            var opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            build(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }

        private static List<Transform> Markers(Scene scene, string name)
        {
            var result = new List<Transform>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    result.Add(t);
            }

            return result;
        }

        private static void Place(Scene scene, Note prefab, Dictionary<string, NoteData> data)
        {
            foreach (var existing in scene.GetRootGameObjects())
            {
                if (existing.name == RootName)
                    Object.DestroyImmediate(existing);
            }

            var previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            var root = new GameObject(RootName);
            SceneManager.SetActiveScene(previous);

            var placed = 0;
            foreach (var entry in Entries)
            {
                if (entry.scene != scene.name)
                    continue;
                Transform marker = null;
                if (!string.IsNullOrEmpty(entry.marker))
                {
                    var markers = Markers(scene, entry.marker);
                    if (entry.index >= markers.Count)
                    {
                        Debug.LogWarning($"[Notes] В {scene.name} нет {entry.marker} №{entry.index + 1} для {entry.id}.");
                        continue;
                    }

                    marker = markers[entry.index];
                    HidePlaceholders(scene, marker.position);
                }

                var pose = entry.pose != null ? entry.pose(marker) : new Pose(marker.position, marker.rotation);
                HidePlaceholders(scene, pose.position);
                if (entry.mount == Mount.Chalk)
                {
                    AddChalk(root.transform, entry, pose, data[entry.id]);
                    placed++;
                    continue;
                }

                var scale = entry.scale > 0f ? entry.scale : 1f;
                if (entry.post)
                    AddPost(root.transform, $"{entry.id}_Post", pose);
                if (entry.stand)
                    AddStand(root.transform, $"{entry.id}_Post", pose, scale);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root.transform);
                instance.name = entry.id;
                if (entry.mount == Mount.Wall)
                {
                    var normal = pose.rotation * Vector3.forward;
                    instance.transform.SetPositionAndRotation(pose.position + normal * WallGap, Quaternion.LookRotation(Vector3.up, normal));
                }
                else
                {
                    var yaw = pose.rotation.eulerAngles.y + 8f * (placed % 2 == 0 ? 1f : -1f);
                    instance.transform.SetPositionAndRotation(pose.position + Vector3.up * 0.012f, Quaternion.Euler(0f, yaw, 0f));
                }

                if (!Mathf.Approximately(scale, 1f))
                {
                    instance.transform.localScale = Vector3.one * scale;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                    var panel = instance.transform.Find("Panel");
                    if (panel != null)
                    {
                        panel.localScale = Vector3.one * (0.001f / scale);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
                    }
                }

                var note = instance.GetComponent<Note>();
                var first = entry.laps != null ? $"{entry.id}_1" : entry.id;
                note.SetData(data[first]);
                PrefabUtility.RecordPrefabInstancePropertyModifications(note);
                if (note.Face != null)
                    PrefabUtility.RecordPrefabInstancePropertyModifications(note.Face);
                if (entry.strokes > 0)
                    AddMarks(instance.transform, InkMat(), new Vector3(PaperWidth * 0.5f - 0.06f, 0.0047f, -PaperHeight * 0.5f + 0.03f), Vector3.right, Vector3.forward,
                        Vector3.up, 0.026f, 0.0035f, entry.strokes, entry.crossed);
                var blood = entry.blood > 0f ? AddBlood(instance.transform, entry.blood) : null;
                if (entry.laps != null)
                {
                    var laps = new NoteData[entry.laps.Length];
                    for (var i = 0; i < laps.Length; i++)
                        laps[i] = data[$"{entry.id}_{i + 1}"];
                    if (blood != null)
                        blood.SetActive(false);
                    instance.AddComponent<LoopNote>().Setup(laps, blood, laps.Length);
                }

                placed++;
            }

            foreach (var spare in Markers(scene, "Marker_Note"))
                HidePlaceholders(scene, spare.position);

            if (scene.name == ForestGraybox.SceneName)
                AddLamps(scene, root.transform);

            Debug.Log($"[Notes] {scene.name}: расставлено записок {placed}");
        }

        private static Material InkMat() => MutantPrefabBuilder.Mat("Note_Ink", new Color(0.12f, 0.12f, 0.16f), Color.black);

        private static void AddChalk(Transform parent, Entry entry, Pose pose, NoteData note)
        {
            var normal = pose.rotation * Vector3.forward;
            var go = GrayboxKit.Frame(parent, entry.id, pose.position, Quaternion.LookRotation(-normal, Vector3.up));
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("Writing", typeof(RectTransform));
            canvasGo.transform.SetParent(go.transform, false);
            var rect = (RectTransform)canvasGo.transform;
            rect.sizeDelta = ChalkSize / 0.001f;
            rect.localScale = Vector3.one * 0.001f;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 1f;
            var text = Label(canvasGo.transform, "Text", font, 120, FontStyle.Italic, ChalkColor);
            Stretch(text.rectTransform, 40f, 30f, 40f, 260f);
            text.alignment = TextAnchor.UpperLeft;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 40;
            text.resizeTextMaxSize = 120;
            text.lineSpacing = 0.95f;
            var chalk = MutantPrefabBuilder.Mat("Note_Chalk", new Color(0.85f, 0.85f, 0.8f), new Color(0.14f, 0.14f, 0.13f));
            AddMarks(go.transform, chalk, new Vector3(ChalkSize.x * 0.5f - 0.6f, -ChalkSize.y * 0.5f + 0.13f, -0.002f), Vector3.right, Vector3.up, Vector3.back,
                0.2f, 0.022f, entry.strokes, entry.crossed);
            go.AddComponent<ChalkNote>().Setup(note, text, entry.strokes, entry.crossed);
        }

        private static void AddMarks(Transform parent, Material material, Vector3 origin, Vector3 right, Vector3 up, Vector3 normal, float height, float width, int count,
            bool crossed)
        {
            var group = new GameObject(MarkName);
            group.transform.SetParent(parent, false);
            var basis = Quaternion.LookRotation(up, normal);
            var gap = height * 0.42f;
            var thickness = Mathf.Max(0.0006f, width * 0.15f);
            for (var i = 0; i < count; i++)
                Stroke(group.transform, $"{StrokeName}_{i}", origin + right * (i * gap), basis * Quaternion.Euler(0f, i % 2 == 0 ? 3f : -4f, 0f),
                    new Vector3(width, thickness, height), material);
            if (!crossed)
                return;
            var center = origin + right * (count * gap + gap * 0.35f);
            var cross = new GameObject(CrossName);
            cross.transform.SetParent(group.transform, false);
            Stroke(cross.transform, "Line_A", center, basis * Quaternion.Euler(0f, 38f, 0f), new Vector3(width, thickness, height * 0.85f), material);
            Stroke(cross.transform, "Line_B", center, basis * Quaternion.Euler(0f, -38f, 0f), new Vector3(width, thickness, height * 0.85f), material);
        }

        private static void Stroke(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void AddLamps(Scene scene, Transform root)
        {
            var group = GrayboxKit.Group(root, "Lamps").transform;
            var house2 = Markers(scene, "Marker_House2Note");
            if (house2.Count > 0)
                Lamp(group, "Lamp_House2", house2[0].position + house2[0].rotation * new Vector3(0.38f, 0f, 0.2f));
            var swamp = Markers(scene, "Marker_SwampNote");
            if (swamp.Count > 0)
                Lamp(group, "Lamp_SwampPath", swamp[0].position + swamp[0].rotation * new Vector3(0.55f, 0f, 0f) - Vector3.up * 0.5f);
            if (Markers(scene, "HutInside").Count > 0)
                return;
            var hut = Markers(scene, "Marker_HutNote");
            if (hut.Count > 0)
                Lamp(group, "Lamp_Hut", hut[0].position + hut[0].rotation * new Vector3(-0.3f, 0f, 0.25f));
        }

        private static void Lamp(Transform parent, string name, Vector3 foot)
        {
            var material = MutantPrefabBuilder.Mat("Note_Lantern", new Color(0.3f, 0.24f, 0.16f), new Color(1.5f, 0.9f, 0.42f));
            var body = GrayboxKit.Box(parent, name, foot + Vector3.up * 0.09f, new Vector3(0.1f, 0.18f, 0.1f), GrayMat.Metal, false);
            var renderer = body.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var light = GrayboxKit.PointLight(parent, $"{name}_Light", foot + Vector3.up * 0.4f, 4.5f, 0.8f, LampColor);
            light.renderMode = LightRenderMode.Auto;
        }

        private static GameObject AddBlood(Transform note, float cover)
        {
            var material = MutantPrefabBuilder.Mat("Note_Blood", new Color(0.24f, 0.015f, 0.012f), Color.black);
            var group = new GameObject("Blood");
            group.transform.SetParent(note, false);
            const float width = PaperWidth;
            const float height = PaperHeight;
            var covered = height * Mathf.Clamp01(cover) * (cover >= 1f ? 0.7f : 1f);
            var edge = -height * 0.5f + covered;
            Splat(group.transform, "Main", new Vector3(0.003f, 0f, -height * 0.5f + covered * 0.5f), new Vector3(width + 0.004f, 1f, covered), 0f, material);
            Splat(group.transform, "Drip_0", new Vector3(-0.05f, 0f, edge + 0.012f), new Vector3(0.05f, 1f, 0.035f), 18f, material);
            Splat(group.transform, "Drip_1", new Vector3(0.06f, 0f, edge + 0.02f), new Vector3(0.03f, 1f, 0.05f), -10f, material);
            Splat(group.transform, "Drip_2", new Vector3(0.01f, 0f, edge + 0.008f), new Vector3(0.07f, 1f, 0.02f), 4f, material);
            return group;
        }

        private static void Splat(Transform parent, string name, Vector3 center, Vector3 size, float yaw, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(center.x, 0.0053f, center.z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(size.x, 0.0006f, size.z);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void HidePlaceholders(Scene scene, Vector3 position)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == RootName)
                    continue;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Note" && t.GetComponent<MeshRenderer>() != null && Vector3.Distance(t.position, position) < 0.35f)
                        t.gameObject.SetActive(false);
                }
            }
        }

        public static Note BuildPrefab()
        {
            GrayboxKit.EnsureFolder(MutantPrefabBuilder.PrefabFolder);
            var paperMat = MutantPrefabBuilder.Mat("Note_Paper", new Color(0.86f, 0.83f, 0.74f), new Color(0.1f, 0.095f, 0.08f));
            paperMat.SetFloat("_Smoothness", 0.5f);
            EditorUtility.SetDirty(paperMat);

            var root = new GameObject("Note");
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(PaperWidth, 0.012f, 0.3f);
            collider.center = new Vector3(0f, 0.006f, 0f);
            var body = root.AddComponent<Rigidbody>();
            body.mass = 0.05f;
            body.linearDamping = 4f;
            body.angularDamping = 4f;
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paper.name = "Paper";
            Object.DestroyImmediate(paper.GetComponent<Collider>());
            paper.transform.SetParent(root.transform, false);
            paper.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            paper.transform.localScale = new Vector3(PaperWidth, 0.004f, PaperHeight);
            paper.GetComponent<MeshRenderer>().sharedMaterial = paperMat;
            paper.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var grab = root.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.selectMode = InteractableSelectMode.Single;

            var panel = BuildPanel(root.transform, out var title, out var text);
            var face = BuildFace(root.transform);
            var note = root.AddComponent<Note>();
            note.Setup(null, panel, title, text);
            note.SetFace(face);
            root.AddComponent<NoteRustle>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab.GetComponent<Note>();
        }

        private static Text BuildFace(Transform parent)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Face", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.localPosition = new Vector3(0f, 0.0046f, 0f);
            rect.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            rect.sizeDelta = new Vector2(PaperWidth, PaperHeight) / FaceScale;
            rect.localScale = Vector3.one * FaceScale;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 1f;
            var text = Label(go.transform, "Text", font, 64, FontStyle.Normal, Ink);
            Stretch(text.rectTransform, 80f, 90f, 80f, 270f);
            text.alignment = TextAnchor.UpperLeft;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 28;
            text.resizeTextMaxSize = 72;
            text.lineSpacing = 1f;
            return text;
        }

        public static GameObject BuildPanel(Transform parent, out Text title, out Text body)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Panel", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(380f, 520f);
            rect.localScale = Vector3.one * 0.001f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;

            var background = new GameObject("Background", typeof(RectTransform)).AddComponent<Image>();
            background.transform.SetParent(go.transform, false);
            Stretch(background.rectTransform, 0f, 0f, 0f, 0f);
            background.color = new Color(0.08f, 0.07f, 0.06f, 0.92f);
            background.raycastTarget = false;

            title = Label(go.transform, "Title", font, 26, FontStyle.Bold, new Color(0.93f, 0.86f, 0.7f));
            Stretch(title.rectTransform, 22f, 18f, 22f, 0f);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.sizeDelta = new Vector2(-44f, 64f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -50f);
            title.alignment = TextAnchor.MiddleLeft;

            body = Label(go.transform, "Body", font, 20, FontStyle.Normal, new Color(0.86f, 0.84f, 0.78f));
            Stretch(body.rectTransform, 22f, 90f, 22f, 20f);
            body.alignment = TextAnchor.UpperLeft;
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = 12;
            body.resizeTextMaxSize = 20;
            body.lineSpacing = 1.05f;

            go.SetActive(false);
            return go;
        }

        private static Text Label(Transform parent, string name, Font font, int size, FontStyle style, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
