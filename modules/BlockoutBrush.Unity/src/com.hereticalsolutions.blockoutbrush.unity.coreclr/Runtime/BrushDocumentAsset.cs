using System.IO;

using UnityEngine;
using HereticalSolutions.BlockoutBrush.IO;

namespace HereticalSolutions.BlockoutBrush.Unity
{
    /// <summary>
    /// Text-asset wrapper for a .bmap document: the raw text asset plus
    /// generated previews. Load/save go through BmapFormat.
    /// </summary>
    [CreateAssetMenu(
        fileName = "BrushDocument",
        menuName = "Heretical/BlockoutBrush/Brush Document",
        order = 0)]
    public sealed class BrushDocumentAsset : ScriptableObject
    {
        [TextArea(10, 40)]
        [SerializeField]
        private string _text = BmapFormat.Header + "\n";

        /// <summary>Raw .bmap text.</summary>
        public string Text
        {
            get => _text;
            set => _text = value ?? string.Empty;
        }

        public BrushDocument Load()
        {
            using var reader = new StringReader(_text ?? string.Empty);
            return BmapFormat.Read(reader);
        }

        public void Save(BrushDocument document)
        {
            using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
            BmapFormat.Write(document, writer);
            _text = writer.ToString();

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
    }
}
