using System;

namespace Sdvig.Yard
{
    public static class DistrictGrid
    {
        public const int Step=64;

        public static int Count(float size)
        {
            if (!(size>0) || size!=Math.Floor(size)) throw new ArgumentOutOfRangeException(nameof(size));
            return checked((int)Math.Ceiling(size/Step));
        }

        public static int Span(int origin,float size) => Math.Min(Step,(int)size-origin);
        public static int Index(float point,int count) => Math.Max(0,Math.Min(count-1,(int)(point/Step)));
    }
}
