using UnityEngine;
using UnityEngine.UI;

namespace Vesper.Notes
{
    public class ChalkNote : MonoBehaviour
    {
        [SerializeField] private NoteData data;
        [SerializeField] private Text label;
        [Tooltip("Черты-метка героя под надписью")]
        [SerializeField, Min(0)] private int strokes;
        [SerializeField] private bool crossed;

        public NoteData Data => data;
        public string Shown => label != null ? label.text : string.Empty;
        public int Strokes => strokes;
        public bool Crossed => crossed;

        public void Setup(NoteData noteData, Text text, int markStrokes, bool markCrossed)
        {
            data = noteData;
            label = text;
            strokes = markStrokes;
            crossed = markCrossed;
            Fill();
        }

        private void Awake() => Fill();

        private void Fill()
        {
            if (data != null && label != null)
                label.text = data.body;
        }
    }
}
