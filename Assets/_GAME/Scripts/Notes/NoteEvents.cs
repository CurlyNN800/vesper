using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Notes
{
    public static class NoteEvents
    {
        private static readonly HashSet<NoteData> ReadNotes = new HashSet<NoteData>();

        public static event Action<NoteData> Read;
        public static event Action<NoteData> FirstRead;
        public static event Action<NoteData> Closed;

        public static int ReadCount => ReadNotes.Count;

        public static bool WasRead(NoteData note) => note != null && ReadNotes.Contains(note);

        internal static void RaiseRead(NoteData note)
        {
            if (note == null)
                return;
            Read?.Invoke(note);
            if (ReadNotes.Add(note))
            {
                Debug.Log($"[Notes] Прочитана записка «{note.title}» ({ReadNotes.Count})");
                FirstRead?.Invoke(note);
            }
        }

        internal static void RaiseClosed(NoteData note)
        {
            if (note != null)
                Closed?.Invoke(note);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ReadNotes.Clear();
            Read = null;
            FirstRead = null;
            Closed = null;
        }
    }
}
