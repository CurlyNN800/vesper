using UnityEngine;

namespace Vesper.Notes
{
    [CreateAssetMenu(fileName = "Note", menuName = "Vesper/Note")]
    public class NoteData : ScriptableObject
    {
        public string title;
        [TextArea(6, 16)] public string body;
    }
}
