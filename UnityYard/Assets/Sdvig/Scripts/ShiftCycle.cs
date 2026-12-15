using System;

namespace Sdvig
{
    // Game minutes pass once a second while the campaign has a player, in any location.
    public readonly struct ShiftCycle
    {
        public const int Frequency=30;
        public const int Start=14*60+30;
        public const int DayLength=24*60;
        public readonly int Day,Minute;
        public readonly float Hour,Rain,Cloud,Sun,Twilight;
        static float Fade(float start,float end,float v)
        {
            float t=Math.Max(0f,Math.Min(1f,(v-start)/(end-start)));
            return t*t*(3f-2f*t);
        }
        public ShiftCycle(double seconds)
        {
            double now=Math.Max(0,seconds)+Start;
            Day=(int)(now/DayLength);
            Minute=(int)(now%DayLength);
            Hour=(float)(now%DayLength/60.0);
            Sun=Fade(5,7.5f,Hour)*(1-Fade(17.6f,20.35f,Hour));
            Twilight=4*Sun*(1-Sun);
            // Alternate the time of the showers. Both sides of midnight are clear.
            float evening=Math.Abs(Hour-(16.95f+Day%3*.32f));
            float morning=Math.Abs(Hour-(8.5f+Day%4*.4f));
            float storm=Math.Min(evening,morning);
            Rain=(1-Fade(.58f,1.15f,storm))*(evening<morning?1f:.7f);
            Cloud=1-Fade(.94f,2.05f,storm);
        }
        public string TimeLabel=>(Minute/60).ToString("00")+":"+(Minute%60).ToString("00");
        public string Weather=>Rain>.17f?"Дождь":Cloud>.38f?"Пасмурно":Sun<.08f?"Ночь":
            Twilight>.3f?(Hour<12?"Рассвет":"Закат"):"Ясно";
    }
}
