using UnityEngine;

namespace SoloSurvival
{
    public enum DoorMaterial { Wood, Painted, Metal }
    public enum WindowState { Intact, Chipped, Cracked, Broken }
    public enum WindowFrame { CarvedWood, White }

    // One cell of a texture atlas on a quad (door or window template). Works in the editor too.
    // doors.png: columns closed/open, rows Wood/Painted/Metal.  windows.png: columns Intact..Broken, rows CarvedWood/White.
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class HousePart : MonoBehaviour
    {
        public int columns = 1, rows = 1;
        public int column, row;

        MaterialPropertyBlock mpb;

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void SetCell(int col, int r) { column = col; row = r; Apply(); }

        public void Apply()
        {
            var rend = GetComponent<Renderer>();
            if (rend == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            rend.GetPropertyBlock(mpb);
            var st = new Vector4(1f / columns, 1f / rows, (float)column / columns, (float)(rows - 1 - row) / rows);
            mpb.SetVector("_BaseMap_ST", st);
            mpb.SetVector("_MainTex_ST", st);
            rend.SetPropertyBlock(mpb);
        }
    }
}
