namespace BusPuzzle3D
{
    internal sealed class MapKeyPickup
    {
        internal readonly MapKeyData Data;
        internal readonly MapKeyVisual Visual;
        internal bool Consumed;

        internal MapKeyPickup(MapKeyData data, MapKeyVisual visual)
        {
            Data = data;
            Visual = visual;
        }
    }
}
