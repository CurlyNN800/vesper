using System;
using System.Collections.Generic;
using UnityEngine;
using Vesper.Debugging;
using UnityEngine.InputSystem;
using Vesper.Level;

namespace Vesper.Events
{
    [DefaultExecutionOrder(-20)]
    public class EventDirector : MonoBehaviour
    {
        private enum Phase
        {
            Pending,
            Inside,
            Done
        }

        [SerializeField] private TrackEventList eventList;
        [Tooltip("Компонент, реализующий ITrackProgress (дрезина)")]
        [SerializeField] private MonoBehaviour progressSource;

        [Header("Отладка")]
        [SerializeField] private Key nextKey = Key.RightBracket;
        [SerializeField] private Key previousKey = Key.LeftBracket;
        [Tooltip("За сколько метров до события ставить дрезину при прыжке")]
        [SerializeField, Min(0f)] private float jumpLead = 15f;
        [Tooltip("Скачок дистанции больше этого за кадр считается телепортом, события между — без срабатывания")]
        [SerializeField, Min(1f)] private float teleportThreshold = 25f;
        [SerializeField] private bool showHint = true;

        private readonly Dictionary<TrackEventKind, List<Action<TrackEvent>>> enterHandlers = new Dictionary<TrackEventKind, List<Action<TrackEvent>>>();
        private readonly Dictionary<TrackEventKind, List<Action<TrackEvent>>> exitHandlers = new Dictionary<TrackEventKind, List<Action<TrackEvent>>>();
        private Phase[] phases = Array.Empty<Phase>();
        private ITrackProgress progress;
        private float lastDistance;
        private bool started;
        private GUIStyle hintStyle;
        private readonly HashSet<TrackEventKind> locationTitles = new HashSet<TrackEventKind>();


        private static readonly (string clip, float distance, string text)[] Thoughts =
        {
            ("vesper_thought_arrival", 0f, "\u0414\u0432\u0435 \u0442\u044b\u0441\u044f\u0447\u0438 \u0441\u043e\u0440\u043e\u043a \u043f\u0435\u0440\u0432\u044b\u0439. \u0414\u0430\u0432\u043d\u043e \u044f \u043d\u0435 \u0433\u043e\u0432\u043e\u0440\u0438\u043b \u044d\u0442\u043e \u0432\u0441\u043b\u0443\u0445. \u041f\u043e\u0441\u043b\u0435 \u043f\u0440\u043e\u0440\u044b\u0432\u0430 \u043d\u0430 \u00ab\u0412\u0435\u0441\u043f\u0435\u0440\u00bb \u0448\u043b\u0438 \u043f\u043e \u0440\u0435\u043b\u044c\u0441\u0430\u043c. \u0422\u0430\u043c \u043f\u0440\u0438\u043d\u0438\u043c\u0430\u043b\u0438 \u043b\u044e\u0434\u0435\u0439, \u043a\u043e\u0440\u043c\u0438\u043b\u0438, \u0434\u0430\u0432\u0430\u043b\u0438 \u043a\u043e\u0439\u043a\u0443 \u043d\u0430 \u043d\u043e\u0447\u044c. \u0414\u0435\u0436\u0443\u0440\u043d\u044b\u0435 \u043e\u0441\u0442\u0430\u0432\u043b\u044f\u043b\u0438 \u043e\u0433\u043d\u0438, \u0447\u0442\u043e\u0431\u044b \u0441 \u043f\u0443\u0442\u0435\u0439 \u0431\u044b\u043b\u043e \u0432\u0438\u0434\u043d\u043e, \u043a\u0443\u0434\u0430 \u0438\u0434\u0442\u0438. \u0415\u0441\u043b\u0438 \u0435\u0449\u0451 \u0433\u043e\u0440\u044f\u0442, \u0434\u043e\u0435\u0434\u0443 \u0438 \u043f\u043e\u0441\u0442\u0443\u0447\u0443."),
            ("vesper_thought_outbreak", 15f, "\u041d\u0430 \u0431\u0430\u0437\u0435 \u0433\u043e\u0432\u043e\u0440\u0438\u043b\u0438, \u0447\u0442\u043e \u043f\u043e\u0441\u043b\u0435 \u0443\u043a\u0443\u0441\u0430 \u043d\u0430\u0434\u043e \u0441\u043b\u0435\u0434\u0438\u0442\u044c \u0437\u0430 \u0440\u0443\u043a\u043e\u0439. \u0421\u043d\u0430\u0447\u0430\u043b\u0430 \u043d\u0435\u043c\u0435\u044e\u0442 \u043f\u0430\u043b\u044c\u0446\u044b, \u043f\u043e\u0442\u043e\u043c \u043d\u0430\u0447\u0438\u043d\u0430\u0435\u0442 \u0442\u0440\u044f\u0441\u0442\u0438. \u041e\u0434\u0438\u043d \u0434\u0435\u0436\u0443\u0440\u043d\u044b\u0439 \u043f\u043e\u0441\u043b\u0435 \u0443\u043a\u0443\u0441\u0430 \u0435\u0449\u0451 \u0434\u0432\u043e\u0435 \u0441\u0443\u0442\u043e\u043a \u043e\u0442\u0432\u0435\u0447\u0430\u043b \u043d\u0430\u043c \u0438\u0437-\u0437\u0430 \u0434\u0432\u0435\u0440\u0438. \u041d\u0430 \u0442\u0440\u0435\u0442\u044c\u0438 \u0437\u0430 \u0434\u0432\u0435\u0440\u044c\u044e \u043a\u0442\u043e-\u0442\u043e \u0437\u0430\u0441\u043a\u0440\u0451\u0431, \u043a\u043e\u0433\u0434\u0430 \u044f \u043d\u0430\u0437\u0432\u0430\u043b \u0435\u0433\u043e \u043f\u043e \u0438\u043c\u0435\u043d\u0438."),
            ("vesper_thought_route", 35f, "\u0412 \u0442\u0443 \u043d\u043e\u0447\u044c \u043d\u0430\u0441 \u0431\u044b\u043b\u043e \u0442\u0440\u043e\u0435. \u0423 \u043e\u0434\u043d\u043e\u0433\u043e \u0431\u044b\u043b \u043a\u043b\u044e\u0447 \u043e\u0442 \u0434\u0440\u0435\u0437\u0438\u043d\u044b, \u0443 \u0432\u0442\u043e\u0440\u043e\u0433\u043e \u0444\u043e\u043d\u0430\u0440\u044c. \u042f \u043f\u043e\u043c\u043d\u044e, \u043a\u0430\u043a \u043e\u043d \u0441\u0432\u0435\u0442\u0438\u043b \u043c\u043d\u0435 \u043f\u0440\u044f\u043c\u043e \u0432 \u043b\u0438\u0446\u043e \u0438 \u0432\u0435\u043b\u0435\u043b \u0437\u0430\u0436\u0430\u0442\u044c \u0440\u0430\u043d\u0443. \u0410 \u0432\u043e\u0442 \u043a\u0430\u043a \u044f \u043e\u043a\u0430\u0437\u0430\u043b\u0441\u044f \u0437\u0434\u0435\u0441\u044c \u043e\u0434\u0438\u043d \u2014 \u043d\u0435 \u043f\u043e\u043c\u043d\u044e. \u0412\u043f\u0435\u0440\u0435\u0434\u0438 \u043f\u0443\u0442\u0435\u0432\u043e\u0439 \u0434\u043e\u043c. \u041c\u043e\u0436\u0435\u0442, \u0442\u0430\u043c \u043d\u0430\u0439\u0434\u0451\u0442\u0441\u044f \u0445\u043e\u0442\u044c \u0447\u0442\u043e-\u043d\u0438\u0431\u0443\u0434\u044c."),
            ("vesper_thought_hut", 108f, "\u041c\u044b \u043d\u043e\u0447\u0435\u0432\u0430\u043b\u0438 \u0432 \u044d\u0442\u043e\u043c \u0434\u043e\u043c\u0435. \u041a\u0443\u0440\u0442\u043a\u0443 \u043e\u043d \u043f\u043e\u043b\u043e\u0436\u0438\u043b \u043d\u0430 \u043f\u043e\u0434\u043e\u043a\u043e\u043d\u043d\u0438\u043a, \u043f\u043e\u0434\u0430\u043b\u044c\u0448\u0435 \u043e\u0442 \u043f\u0435\u0447\u043a\u0438: \u0431\u043e\u044f\u043b\u0441\u044f, \u0447\u0442\u043e \u043f\u0440\u043e\u0436\u0436\u0451\u0442 \u0440\u0443\u043a\u0430\u0432. \u041f\u043e\u043c\u043d\u044e \u0434\u0430\u0436\u0435, \u043a\u0430\u043a \u043f\u043e\u0434 \u0443\u0442\u0440\u043e \u043e\u043d \u043f\u043e\u043f\u0440\u043e\u0441\u0438\u043b \u043e\u0442\u0432\u0435\u0440\u043d\u0443\u0442\u044c \u0444\u043e\u043d\u0430\u0440\u044c. \u0413\u043e\u0432\u043e\u0440\u0438\u043b, \u0447\u0442\u043e \u0437\u0430\u043a\u0440\u044b\u043b \u0433\u043b\u0430\u0437\u0430, \u0430 \u0441\u0432\u0435\u0442 \u0432\u0441\u0451 \u0440\u0430\u0432\u043d\u043e \u043d\u0435 \u043f\u0440\u043e\u043f\u0430\u0434\u0430\u043b."),
            ("vesper_thought_swamp", 190f, "\u0423 \u0432\u043e\u0434\u044b \u0442\u043e\u0440\u0447\u0438\u0442 \u0440\u0435\u043c\u0435\u043d\u044c. \u041d\u0430\u0448 \u0440\u044e\u043a\u0437\u0430\u043a. \u0422\u043e\u0433\u0434\u0430 \u043e\u043d \u0441\u043e\u0441\u043a\u043e\u043b\u044c\u0437\u043d\u0443\u043b \u0441 \u043d\u0430\u0441\u0442\u0438\u043b\u0430, \u0438 \u043c\u044b \u0435\u0449\u0451 \u0441\u043f\u043e\u0440\u0438\u043b\u0438, \u0441\u0442\u043e\u0438\u0442 \u043b\u0438 \u0437\u0430 \u043d\u0438\u043c \u043b\u0435\u0437\u0442\u044c. \u041f\u0430\u0442\u0440\u043e\u043d\u044b \u043f\u0435\u0440\u0435\u0441\u0447\u0438\u0442\u0430\u043b\u0438 \u0443\u0436\u0435 \u043d\u0430 \u0441\u0443\u0445\u043e\u043c \u043c\u0435\u0441\u0442\u0435. \u0412\u043e\u0441\u0435\u043c\u044c \u043d\u0430 \u0434\u0432\u043e\u0438\u0445. \u041e\u043d \u043f\u043e\u043f\u0440\u043e\u0441\u0438\u043b \u043e\u0441\u0442\u0430\u0432\u0438\u0442\u044c \u0435\u043c\u0443 \u043e\u0434\u0438\u043d. \u042f \u0443\u0431\u0440\u0430\u043b \u0438\u0445 \u0432 \u043a\u0430\u0440\u043c\u0430\u043d \u0438 \u0441\u0434\u0435\u043b\u0430\u043b \u0432\u0438\u0434, \u0447\u0442\u043e \u043d\u0435 \u0440\u0430\u0441\u0441\u043b\u044b\u0448\u0430\u043b."),
            ("vesper_thought_bridge", 420f, "\u0414\u0435\u0440\u0436\u0438\u0442\u0441\u044f \u0435\u0449\u0451. \u041d\u0430 \u0441\u0435\u0440\u0435\u0434\u0438\u043d\u0435 \u043c\u043e\u0441\u0442\u0430 \u043e\u0431\u044b\u0447\u043d\u043e \u0443\u0436\u0435 \u043b\u043e\u0432\u0438\u043b\u0430 \u0440\u0430\u0446\u0438\u044f. \u041c\u044b \u0432\u044b\u0445\u043e\u0434\u0438\u043b\u0438 \u043d\u0430 \u0441\u0432\u044f\u0437\u044c, \u0438 \u0434\u0435\u0436\u0443\u0440\u043d\u044b\u0439 \u0441\u043f\u0440\u0430\u0448\u0438\u0432\u0430\u043b, \u0441\u043a\u043e\u043b\u044c\u043a\u043e \u043d\u0430\u0441 \u0438 \u0435\u0441\u0442\u044c \u043b\u0438 \u0440\u0430\u043d\u0435\u043d\u044b\u0435. \u0421\u0435\u0439\u0447\u0430\u0441 \u0431\u044b \u0443\u0441\u043b\u044b\u0448\u0430\u0442\u044c \u0445\u043e\u0442\u044c \u043a\u043e\u0433\u043e-\u043d\u0438\u0431\u0443\u0434\u044c. \u042f \u0431\u044b \u0434\u0430\u0436\u0435 \u043d\u0435 \u0437\u043d\u0430\u043b, \u0447\u0442\u043e \u043e\u0442\u0432\u0435\u0442\u0438\u0442\u044c \u043d\u0430 \u043f\u0435\u0440\u0432\u044b\u0439 \u0432\u043e\u043f\u0440\u043e\u0441."),
            ("vesper_thought_finger", 770f, "\u041d\u0430 \u0431\u0430\u0437\u0435 \u043f\u043e\u043a\u0430\u0437\u044b\u0432\u0430\u043b\u0438 \u043f\u0440\u043e\u0441\u0442\u043e\u0439 \u0441\u043f\u043e\u0441\u043e\u0431 \u043f\u0440\u043e\u0432\u0435\u0440\u0438\u0442\u044c \u0440\u0443\u043a\u0443. \u0417\u0430\u043a\u0440\u044b\u0432\u0430\u0435\u0448\u044c \u0433\u043b\u0430\u0437\u0430 \u0438 \u043f\u043e \u043e\u0447\u0435\u0440\u0435\u0434\u0438 \u043a\u0430\u0441\u0430\u0435\u0448\u044c\u0441\u044f \u0431\u043e\u043b\u044c\u0448\u0438\u043c \u043f\u0430\u043b\u044c\u0446\u0435\u043c \u043e\u0441\u0442\u0430\u043b\u044c\u043d\u044b\u0445. \u041e\u043d \u043f\u043e\u043f\u0440\u043e\u0431\u043e\u0432\u0430\u043b, \u043a\u043e\u0433\u0434\u0430 \u044f \u043c\u0435\u043d\u044f\u043b \u0431\u0438\u043d\u0442. \u0421\u043a\u0430\u0437\u0430\u043b, \u0447\u0442\u043e \u0432\u0441\u0451 \u043f\u043e\u043b\u0443\u0447\u0438\u043b\u043e\u0441\u044c. \u0410 \u043f\u043e\u0442\u043e\u043c \u0432\u0437\u044f\u043b \u0444\u043e\u043d\u0430\u0440\u044c \u0438 \u0432\u044b\u0440\u043e\u043d\u0438\u043b \u0435\u0433\u043e, \u0434\u0430\u0436\u0435 \u043d\u0435 \u0437\u0430\u043c\u0435\u0442\u0438\u0432."),
            ("vesper_thought_station", 810f, "\u042f \u043f\u043e\u043c\u043d\u044e \u044d\u0442\u0438 \u0434\u043e\u043c\u0430 \u0441\u043e \u0441\u0442\u043e\u0440\u043e\u043d\u044b \u0431\u0430\u0437\u044b. \u0422\u043e\u0433\u0434\u0430 \u043c\u044b \u0435\u0445\u0430\u043b\u0438 \u0432 \u043b\u0435\u0441, \u0438 \u0432 \u043e\u0434\u043d\u043e\u043c \u043e\u043a\u043d\u0435 \u0435\u0449\u0451 \u0433\u043e\u0440\u0435\u043b \u0441\u0432\u0435\u0442. \u0422\u0440\u0435\u0442\u0438\u0439 \u043f\u0440\u0435\u0434\u043b\u043e\u0436\u0438\u043b \u043e\u0441\u0442\u0430\u043d\u043e\u0432\u0438\u0442\u044c\u0441\u044f \u0438 \u043f\u043e\u0441\u043c\u043e\u0442\u0440\u0435\u0442\u044c, \u0435\u0441\u0442\u044c \u043b\u0438 \u0442\u0430\u043c \u043a\u0442\u043e. \u041c\u044b \u043f\u0440\u043e\u0435\u0445\u0430\u043b\u0438 \u043c\u0438\u043c\u043e. \u0422\u0435\u043f\u0435\u0440\u044c \u044f \u0441\u043c\u043e\u0442\u0440\u044e \u043d\u0430 \u0442\u0435 \u0436\u0435 \u043e\u043a\u043d\u0430 \u0441 \u0434\u0440\u0443\u0433\u043e\u0439 \u0441\u0442\u043e\u0440\u043e\u043d\u044b \u0438 \u0436\u0434\u0443, \u0447\u0442\u043e \u043e\u0434\u043d\u043e \u0438\u0437 \u043d\u0438\u0445 \u0437\u0430\u0433\u043e\u0440\u0438\u0442\u0441\u044f."),
            ("vesper_thought_second_pass", 1080f, "\u0422\u0430 \u0436\u0435 \u0442\u0440\u0435\u0449\u0438\u043d\u0430 \u0443 \u043a\u0440\u0430\u044f. \u0422\u0430 \u0436\u0435 \u0431\u0443\u043c\u0430\u0436\u043a\u0430 \u043d\u0430 \u0441\u0442\u0435\u043d\u0435. \u042f \u0443\u0436\u0435 \u043f\u0440\u043e\u0435\u0437\u0436\u0430\u043b \u044d\u0442\u0443 \u043f\u043b\u0430\u0442\u0444\u043e\u0440\u043c\u0443 \u0438 \u0442\u043e\u0447\u043d\u043e \u043f\u043e\u043c\u043d\u044e, \u0433\u0434\u0435 \u043e\u043d \u0441\u0442\u043e\u044f\u043b. \u0421\u0435\u0439\u0447\u0430\u0441 \u0442\u0430\u043c \u043f\u0443\u0441\u0442\u043e. \u0415\u0441\u043b\u0438 \u0437\u0430 \u043f\u043e\u0432\u043e\u0440\u043e\u0442\u043e\u043c \u043e\u043f\u044f\u0442\u044c \u0443\u0432\u0438\u0436\u0443 \u044d\u0442\u0443 \u0441\u0442\u0435\u043d\u0443, \u0441\u0431\u0440\u043e\u0448\u0443 \u0445\u043e\u0434. \u0425\u043e\u0447\u0443 \u0434\u043e\u0447\u0438\u0442\u0430\u0442\u044c, \u0447\u0442\u043e \u0442\u0430\u043c \u043d\u0430\u043f\u0438\u0441\u0430\u043d\u043e."),
            ("vesper_thought_tunnel", 1240f, "\u041a\u043e\u0433\u0434\u0430 \u043f\u043e\u0433\u0430\u0441 \u0441\u0432\u0435\u0442, \u043a\u0442\u043e-\u0442\u043e \u0441\u043a\u0430\u0437\u0430\u043b \u043c\u043d\u0435 \u0434\u0435\u0440\u0436\u0430\u0442\u044c\u0441\u044f \u0437\u0430 \u0440\u044b\u0447\u0430\u0433. \u041f\u043e\u0442\u043e\u043c \u044f \u0443\u0441\u043b\u044b\u0448\u0430\u043b, \u043a\u0430\u043a \u043e\u043d \u043d\u0430\u0449\u0443\u043f\u044b\u0432\u0430\u0435\u0442 \u043c\u043e\u044e \u0440\u0443\u043a\u0443 \u0432 \u0442\u0435\u043c\u043d\u043e\u0442\u0435. \u042f \u043f\u043e\u043c\u043d\u044e, \u0447\u0442\u043e \u0434\u0435\u0440\u0436\u0430\u043b \u0435\u0433\u043e \u043a\u0440\u0435\u043f\u043a\u043e. \u0422\u043e\u043b\u044c\u043a\u043e \u043a\u0430\u0436\u0434\u044b\u0439 \u0440\u0430\u0437, \u043a\u043e\u0433\u0434\u0430 \u0432\u0441\u043f\u043e\u043c\u0438\u043d\u0430\u044e \u044d\u0442\u043e, \u043d\u0430\u0448\u0438 \u0440\u0443\u043a\u0438 \u043f\u043e\u0447\u0435\u043c\u0443-\u0442\u043e \u043c\u0435\u043d\u044f\u044e\u0442\u0441\u044f \u043c\u0435\u0441\u0442\u0430\u043c\u0438."),
            ("vesper_thought_gate", 1370f, "\u0422\u0440\u0438 \u0447\u0435\u0440\u0442\u044b. \u041c\u044b \u043e\u0441\u0442\u0430\u0432\u0438\u043b\u0438 \u0438\u0445 \u0434\u043b\u044f \u0434\u0435\u0436\u0443\u0440\u043d\u043e\u0433\u043e, \u0447\u0442\u043e\u0431\u044b \u043e\u043d \u0437\u043d\u0430\u043b, \u0441\u043a\u043e\u043b\u044c\u043a\u043e \u0447\u0435\u043b\u043e\u0432\u0435\u043a \u0443\u0448\u043b\u043e \u0438 \u0441\u043a\u043e\u043b\u044c\u043a\u0438\u0445 \u0436\u0434\u0430\u0442\u044c \u043e\u0431\u0440\u0430\u0442\u043d\u043e. \u042f \u0434\u0435\u0440\u0436\u0430\u043b \u0444\u043e\u043d\u0430\u0440\u044c, \u043f\u043e\u043a\u0430 \u043e\u043d \u043f\u0438\u0441\u0430\u043b. \u041f\u043e\u043c\u043d\u044e, \u043a\u0430\u043a \u043c\u0435\u043b \u0445\u0440\u0443\u0441\u0442\u043d\u0443\u043b \u043d\u0430 \u0442\u0440\u0435\u0442\u044c\u0435\u0439 \u0447\u0435\u0440\u0442\u0435. \u0417\u043d\u0430\u0447\u0438\u0442, \u044f \u0443\u0436\u0435 \u0441\u0442\u043e\u044f\u043b \u0443 \u044d\u0442\u0438\u0445 \u0432\u043e\u0440\u043e\u0442. \u041f\u043e\u0447\u0435\u043c\u0443 \u0442\u043e\u0433\u0434\u0430 \u044f \u0436\u0434\u0443, \u0447\u0442\u043e \u043c\u043d\u0435 \u0441\u0435\u0439\u0447\u0430\u0441 \u043e\u0442\u043a\u0440\u043e\u044e\u0442?"),
            ("vesper_thought_base", 1410f, "\u041e\u0433\u043d\u0438 \u0433\u043e\u0440\u044f\u0442. \u0423 \u0432\u043e\u0440\u043e\u0442 \u043b\u0435\u0436\u0430\u0442 \u043b\u044e\u0434\u0438, \u0430 \u0438\u0437 \u0431\u0443\u0434\u043a\u0438 \u043d\u0438\u043a\u0442\u043e \u043d\u0435 \u0432\u044b\u0445\u043e\u0434\u0438\u0442. \u0420\u0430\u043d\u044c\u0448\u0435 \u043d\u0430\u0441 \u0437\u0430\u043c\u0435\u0447\u0430\u043b\u0438 \u0435\u0449\u0451 \u043d\u0430 \u043f\u043e\u0434\u0445\u043e\u0434\u0435. \u0415\u0441\u043b\u0438 \u0434\u0435\u0436\u0443\u0440\u043d\u044b\u0439 \u0443\u0441\u043f\u0435\u043b \u0432\u043a\u043b\u044e\u0447\u0438\u0442\u044c \u0437\u0430\u043f\u0438\u0441\u044c, \u043e\u043d\u0430 \u0434\u043e\u043b\u0436\u043d\u0430 \u0431\u044b\u0442\u044c \u0443 \u043f\u0435\u0440\u0435\u0434\u0430\u0442\u0447\u0438\u043a\u0430. \u041f\u043e\u0441\u043c\u043e\u0442\u0440\u044e, \u0434\u043e \u043a\u0430\u043a\u043e\u0433\u043e \u0447\u0430\u0441\u0430 \u043e\u043d \u043e\u0441\u0442\u0430\u0432\u0430\u043b\u0441\u044f \u043d\u0430 \u0441\u0432\u044f\u0437\u0438."),
            ("vesper_thought_radio", 1490f, "\u0412\u043e\u0442 \u043e\u0442\u043a\u0443\u0434\u0430 \u0448\u0451\u043b \u0441\u0438\u0433\u043d\u0430\u043b. \u041e\u043d \u043f\u043e\u0432\u0442\u043e\u0440\u044f\u0435\u0442\u0441\u044f \u0441 \u043e\u0434\u043d\u043e\u0433\u043e \u0438 \u0442\u043e\u0433\u043e \u0436\u0435 \u043c\u0435\u0441\u0442\u0430. \u041a\u0442\u043e-\u0442\u043e \u043e\u0441\u0442\u0430\u0432\u0438\u043b \u0440\u0430\u0446\u0438\u044e \u0440\u0430\u0431\u043e\u0442\u0430\u0442\u044c, \u043a\u043e\u0433\u0434\u0430 \u0431\u0430\u0437\u0430 \u0443\u0436\u0435 \u0437\u0430\u043c\u043e\u043b\u0447\u0430\u043b\u0430. \u041f\u043e\u043f\u0440\u043e\u0431\u0443\u044e \u043f\u043e\u0439\u043c\u0430\u0442\u044c \u0447\u0430\u0441\u0442\u043e\u0442\u0443. \u041c\u043e\u0436\u0435\u0442, \u0443\u0441\u043b\u044b\u0448\u0443, \u043a\u0443\u0434\u0430 \u0443\u0448\u043b\u0438 \u0442\u0435, \u043a\u0442\u043e \u0443\u0441\u043f\u0435\u043b \u0432\u044b\u0431\u0440\u0430\u0442\u044c\u0441\u044f."),
        };
        private AudioSource narration;
        private Coroutine narrationSubtitles;
        private int thoughtIndex;
        private float nextThought;
        private bool routeStarted;

        private void PlayThought(float distance)
        {
            if (thoughtIndex >= Thoughts.Length || Camera.main == null ||
                Vesper.UI.GameFlow.Instance?.Current != Vesper.UI.GameFlow.State.Playing ||
                Vesper.Cutscenes.VideoCutscene.Active != null ||
                Vesper.Flashbacks.Flashback.Instance?.Running == true ||
                Vesper.Finale.FinaleEvents.Started || Narrating)
                return;

            if (!routeStarted)
            {
                routeStarted = true;
                nextThought = Time.time + 1.8f;
                if (distance > 120f)
                {
                    while (thoughtIndex + 1 < Thoughts.Length && Thoughts[thoughtIndex + 1].distance <= distance)
                        thoughtIndex++;
                }
            }

            var line = Thoughts[thoughtIndex];
            if (distance < line.distance || Time.time < nextThought || Vesper.Cutscenes.SubtitleCard.Visible)
                return;

            thoughtIndex++;
            nextThought = Time.time + PlayNarration(line.clip, line.text) + 1.65f;
        }

        public float PlayNarration(string clip, string text)
        {
            if (narration == null)
            {
                narration = gameObject.AddComponent<AudioSource>();
                narration.playOnAwake = false;
                narration.spatialBlend = 0f;
                narration.priority = 0;
            }

            StopNarration();
            narration.clip = Resources.Load<AudioClip>("Audio/" + clip);
            narration.volume = Vesper.Audio.AudioManager.MasterVolume;
            var duration = Mathf.Max(6f, narration.clip != null ? narration.clip.length + 0.6f : 0f);
            if (narration.clip != null)
            {
                narration.Play();
                narrationSubtitles = Vesper.Cutscenes.SubtitleCard.PlayTimed(this, clip, text, duration);
            }
            else
            {
                Vesper.Cutscenes.SubtitleCard.Show(text, duration);
                Debug.LogWarning("[Narration] Не найден клип " + clip, this);
            }
            return duration;
        }

        public void StopNarration()
        {
            if (narration != null)
                narration.Stop();
            if (narrationSubtitles != null)
            {
                StopCoroutine(narrationSubtitles);
                narrationSubtitles = null;
                Vesper.Cutscenes.SubtitleCard.Hide();
            }
        }

        private void ShowStopMarker(float distance)
        {
            if (Vesper.UI.GameFlow.Instance?.Current != Vesper.UI.GameFlow.State.Playing ||
                Vesper.Cutscenes.VideoCutscene.Active != null || Vesper.Cutscenes.SubtitleCard.Visible ||
                Camera.main == null)
                return;

            foreach (var e in eventList.events)
            {
                if (distance < e.distance - 14f || distance >= e.End || locationTitles.Contains(e.kind))
                    continue;

                var text = e.kind switch
                {
                    TrackEventKind.HutStop => "Путевой дом. Сбавьте ход и осмотрите дверь и дом.",
                    TrackEventKind.Station => "Станция. Затормозите у турели в середине правой платформы. Возьмите пистолет.",
                    TrackEventKind.BaseView => "VESPER. Продолжайте до конца путей. У ворот найдите передатчик.",
                    _ => null
                };
                if (text == null)
                    continue;
                Vesper.Cutscenes.SubtitleCard.Show(text, 6f);
                if (Vesper.Cutscenes.SubtitleCard.Visible)
                    locationTitles.Add(e.kind);
                return;
            }
        }

        public static EventDirector Instance { get; private set; }

        public event Action<TrackEvent> Entered;
        public event Action<TrackEvent> Exited;
        public event Action<TrackEvent> Jumped;

        public TrackEventList List => eventList;
        public ITrackProgress Progress => progress;
        public bool Narrating => narration != null && narration.isPlaying;
        public float Distance => progress != null ? progress.GlobalDistance : 0f;

        public void Setup(TrackEventList list, MonoBehaviour source)
        {
            eventList = list;
            progressSource = source;
        }

        public void Subscribe(TrackEventKind kind, Action<TrackEvent> onEnter, Action<TrackEvent> onExit = null)
        {
            if (onEnter != null)
                Handlers(enterHandlers, kind).Add(onEnter);
            if (onExit != null)
                Handlers(exitHandlers, kind).Add(onExit);
        }

        public void Unsubscribe(TrackEventKind kind, Action<TrackEvent> onEnter, Action<TrackEvent> onExit = null)
        {
            if (onEnter != null && enterHandlers.TryGetValue(kind, out var a))
                a.Remove(onEnter);
            if (onExit != null && exitHandlers.TryGetValue(kind, out var b))
                b.Remove(onExit);
        }

        public bool IsInside(TrackEventKind kind)
        {
            if (eventList == null)
                return false;
            for (var i = 0; i < eventList.events.Count; i++)
            {
                if (eventList.events[i].kind == kind && phases[i] == Phase.Inside)
                    return true;
            }

            return false;
        }

        public bool Trigger(TrackEventKind kind)
        {
            if (eventList == null)
                return false;
            var any = false;
            for (var i = 0; i < eventList.events.Count; i++)
            {
                var e = eventList.events[i];
                if (e.kind != kind || !e.manual || phases[i] == Phase.Done)
                    continue;
                phases[i] = Phase.Done;
                Fire(e, true);
                any = true;
            }

            return any;
        }

        public TrackEvent Next(float distance)
        {
            if (eventList == null)
                return null;
            foreach (var e in eventList.events)
            {
                if (!e.manual && e.distance > distance + 0.01f)
                    return e;
            }

            return null;
        }

        public TrackEvent Previous(float distance)
        {
            if (eventList == null)
                return null;
            TrackEvent result = null;
            foreach (var e in eventList.events)
            {
                if (!e.manual && e.distance < distance - jumpLead - 1f)
                    result = e;
            }

            return result;
        }

        public void JumpTo(TrackEvent e)
        {
            if (e == null || progress == null)
                return;
            var current = progress.GlobalDistance;
            var target = e.distance - jumpLead;
            if (e.distance > current && target <= current + 0.5f)
                target = e.distance - 1f;
            progress.PlaceAt(Mathf.Max(0f, target));
            Debug.Log($"[EventDirector] Прыжок к {e}", this);
            Jumped?.Invoke(e);
        }

        public void JumpNext()
        {
            JumpTo(Next(Distance + 0.5f));
        }

        public void JumpPrevious() => JumpTo(Previous(Distance));

        private static List<Action<TrackEvent>> Handlers(Dictionary<TrackEventKind, List<Action<TrackEvent>>> map, TrackEventKind kind)
        {
            if (!map.TryGetValue(kind, out var list))
            {
                list = new List<Action<TrackEvent>>();
                map[kind] = list;
            }

            return list;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[EventDirector] Второй EventDirector отключён.", this);
                enabled = false;
                return;
            }

            Instance = this;
            progress = progressSource as ITrackProgress;
            if (progress == null && progressSource != null)
                progress = progressSource.GetComponent<ITrackProgress>();
            if (eventList == null || progress == null)
            {
                Debug.LogError("[EventDirector] Нужны TrackEventList и источник ITrackProgress.", this);
                enabled = false;
                return;
            }

            eventList.Sort();
            phases = new Phase[eventList.events.Count];
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            HandleKeys();

            var d = progress.GlobalDistance;
            var teleport = !started || Mathf.Abs(d - lastDistance) > teleportThreshold;
            started = true;
            for (var i = 0; i < eventList.events.Count; i++)
            {
                var e = eventList.events[i];
                if (e.manual)
                    continue;
                var phase = phases[i];
                if (d < e.distance)
                {
                    if (phase == Phase.Inside)
                        Fire(e, false);
                    phases[i] = Phase.Pending;
                }
                else if (d < e.End)
                {
                    if (phase == Phase.Inside)
                        continue;
                    if (phase == Phase.Done && !teleport)
                        continue;
                    phases[i] = Phase.Inside;
                    Fire(e, true);
                }
                else
                {
                    if (phase == Phase.Inside)
                        Fire(e, false);
                    else if (phase == Phase.Pending && !teleport)
                    {
                        Fire(e, true);
                        Fire(e, false);
                    }

                    phases[i] = Phase.Done;
                }
            }

            ShowStopMarker(d);
            PlayThought(d);
            lastDistance = d;
        }

        private void Fire(TrackEvent e, bool enter)
        {
            Debug.Log($"[EventDirector] {(enter ? "→" : "←")} {e}", this);
            var map = enter ? enterHandlers : exitHandlers;
            try
            {
                (enter ? Entered : Exited)?.Invoke(e);
                if (map.TryGetValue(e.kind, out var list))
                {
                    foreach (var handler in list.ToArray())
                        handler(e);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (nextKey != Key.None && keyboard[nextKey].wasPressedThisFrame)
                JumpNext();
            if (previousKey != Key.None && keyboard[previousKey].wasPressedThisFrame)
                JumpPrevious();
        }

        private void OnGUI()
        {
            if (!showHint || !OperatorOverlay.Visible || eventList == null || progress == null)
                return;

            hintStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 12, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 5, 5) };
            var d = progress.GlobalDistance;
            var next = Next(d);
            var inside = new List<string>();
            for (var i = 0; i < eventList.events.Count; i++)
            {
                if (phases[i] == Phase.Inside)
                    inside.Add(eventList.events[i].id);
            }

            var text = next != null ? $"Следующее событие: {next.id} ({next.kind}) через {next.distance - d:0} м" : "Событий впереди нет";
            if (inside.Count > 0)
                text += $"\nСейчас: {string.Join(", ", inside)}";
            text += $"\n{previousKey} / {nextKey} — прыжок к предыдущему / следующему";
            GUI.Box(new Rect(Screen.width - 330f, 184f, 320f, 62f), text, hintStyle);
        }
    }
}
