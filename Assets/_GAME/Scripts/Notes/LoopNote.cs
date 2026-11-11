using UnityEngine;
using Vesper.Events;

namespace Vesper.Notes
{
    [RequireComponent(typeof(Note))]
    public class LoopNote : MonoBehaviour
    {
        [Tooltip("Текст записки на 1-м, 2-м, 3-м круге петли")]
        [SerializeField] private NoteData[] laps = new NoteData[3];
        [Tooltip("Кровь на записке: включается с этого круга")]
        [SerializeField] private GameObject blood;
        [SerializeField, Min(1)] private int bloodFromLap = 3;

        private Note note;
        private LoopController loop;
        private int shown = -1;

        public int Lap { get; private set; } = 1;

        public void Setup(NoteData[] lapData, GameObject bloodObject, int bloodLap)
        {
            laps = lapData;
            blood = bloodObject;
            bloodFromLap = bloodLap;
            Apply(1);
        }

        private void Awake()
        {
            note = GetComponent<Note>();
            Apply(1);
        }

        private void OnEnable() => Bind();

        private void OnDisable()
        {
            if (loop != null)
            {
                loop.LoopIteration -= OnIteration;
                loop.LoopEntered -= OnEntered;
            }

            loop = null;
        }

        private void Update()
        {
            if (loop == null)
                Bind();
        }

        private void Bind()
        {
            if (loop != null || LoopController.Instance == null)
                return;
            loop = LoopController.Instance;
            loop.LoopIteration += OnIteration;
            loop.LoopEntered += OnEntered;
            OnIteration(loop.Iteration);
        }

        private void OnEntered() => Apply(1);

        private void OnIteration(int iteration) => Apply(iteration + 1);

        private void Apply(int lap)
        {
            if (laps == null || laps.Length == 0)
                return;
            lap = Mathf.Clamp(lap, 1, laps.Length);
            if (lap == shown)
                return;
            shown = lap;
            Lap = lap;
            var data = laps[lap - 1];
            if (note == null)
                note = GetComponent<Note>();
            if (data != null && note != null)
                note.SetData(data);
            if (blood != null)
                blood.SetActive(lap >= bloodFromLap);
        }
    }
}
