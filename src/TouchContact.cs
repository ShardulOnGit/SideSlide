namespace SideSlide
{
    /// <summary>One active finger on the touchpad, in normalized pad coordinates (0..1).</summary>
    internal struct TouchContact
    {
        public int Id;
        public double X;
        public double Y;

        public TouchContact(int id, double x, double y)
        {
            Id = id;
            X = x;
            Y = y;
        }

        public override string ToString()
        {
            return string.Format("id={0} x={1:0.000} y={2:0.000}", Id, X, Y);
        }
    }
}
