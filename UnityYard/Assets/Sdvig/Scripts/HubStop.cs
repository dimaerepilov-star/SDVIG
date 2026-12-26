namespace Sdvig
{
    // East yard coordinates in metres. The west layout mirrors the same entrances.
    public readonly struct HubStop
    {
        public const int Private=1, Warehouse=2, Workshop=3, Vendor=4, Clinic=5, Range=6, Garage=7, Power=8, Count=Power;
        public readonly int Id;
        public readonly string Name;
        public readonly float X,Z,Yaw;
        public readonly int Worker;
        HubStop(int id,string name,float x,float z,float yaw,int worker,int side)
        { Id=id;Name=name;X=x*side;Z=z;Yaw=yaw*side;Worker=worker; }

        public static HubStop At(int id,bool west)
        {
            int side=west?1:-1;
            switch(id)
            {
                case Private:return new HubStop(id,"Личный тайник",4.02f,-.72f,-90,0,side);
                case Warehouse:return new HubStop(id,"Общий склад",9.25f,22.03f,180,0,side);
                case Workshop:return new HubStop(id,"Мастерская",5.5f,33.85f,180,3,side);
                case Vendor:return new HubStop(id,"Снабженец",-6.94f,17.35f,131,4,side);
                case Clinic:return new HubStop(id,"Медпункт",8.84f,10.92f,180,1,side);
                case Range:return new HubStop(id,"Полигон",-13.66f,9.52f,85,0,side);
                case Garage:return new HubStop(id,"Водитель",12.39f,18.55f,-116,2,side);
                case Power:return new HubStop(id,"Электрощит",-1.25f,33.85f,180,0,side);
                default:return default;
            }
        }

        public static int Near(bool west,double x,double y,double z)
        {
            if(y<-.3 || y>.45)return 0;
            for(int i=1;i<=Count;i++)
            {
                var place=At(i,west);
                double dx=place.X-x,dz=place.Z-z;
                if(dx*dx+dz*dz<=2.5*2.5)return i;
            }
            return 0;
        }
    }
}
