using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UISlotItem2D : MonoBehaviour
    {
        [SerializeField] private Image background;

        public int Column { get; private set; }
        public int Row { get; private set; }
        public Image Background => background;
        public RectTransform Rect => transform as RectTransform;

        public void SetCoordinates(int column, int row)
        {
            Column = column;
            Row = row;
        }
    }
}
