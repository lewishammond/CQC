namespace CQC.Game.Menu.MapSelect
{
    public static class CarouselIndex
    {
        /// <summary>Wraps <paramref name="index"/> into [0, count). Returns 0 when <paramref name="count"/> is 0 or less.</summary>
        public static int Wrap(int index, int count)
        {
            if (count <= 0)
                return 0;
            int wrapped = index % count;
            return wrapped < 0 ? wrapped + count : wrapped;
        }
    }
}
