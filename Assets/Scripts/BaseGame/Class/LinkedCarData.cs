namespace BusPuzzle3D
{
    // Load-time record; these car IDs are scoped to one CarContainer load.
    public sealed class LinkedCarData
    {
        public int Id { get; }
        public int FirstCarId { get; }
        public int SecondCarId { get; }

        public LinkedCarData(int id, int firstCarId, int secondCarId)
        {
            Id = id;
            FirstCarId = firstCarId;
            SecondCarId = secondCarId;
        }
    }
}
