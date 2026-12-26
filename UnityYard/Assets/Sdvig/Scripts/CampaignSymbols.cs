using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using Object=UnityEngine.Object;
using static Sdvig.Yard.CampaignData;
using static Sdvig.Yard.SectorGeometry;

namespace Sdvig.Yard
{
    internal sealed partial class Campaign
    {

        readonly Dictionary<string,Texture2D> symbols=new Dictionary<string,Texture2D>();
        Texture2D Symbol(StockKind d,bool turned)
        {
            string cacheKey=turned?d.key+"@90":d.key;
            if(symbols.TryGetValue(cacheKey,out var cached))return cached;
            const int side=128;
            var pixels=new Color32[side*side];
            Color32 dark=C("15221F"),steel=C("91A4A4"),edge=C("D6E0D3"),shade=C("526763"),gold=C("D9994C"),
                brass=C("F6C675"),handle=C("955533"),black=C("2D3835"),cloth=C("708270"),strap=C("425849");
            // Draw in a 64-unit square. Mipmaps preserve edges in both the list and the item grid.
            void Paint(int i,int j,Color32 c)
            {
                if(i>=0&&j>=0&&i<side&&j<side)
                    pixels[turned?(side-1-i)*side+side-1-j:(side-1-j)*side+i]=c;
            }
            void Oval(int x,int y,int w,int h,Color32 color)
            {
                for(int j=-h*2;j<=2*h;j++)for(int i=-w*2;i<=w*2;i++)
                    if(i*i*h*h+j*j*w*w<=4*w*w*h*h)Paint(x*2+i,y*2+j,color);
            }
            void Box(int x,int y,int w,int h,Color32 color)
            {
                for(int j=2*y;j<2*(y+h);j++)for(int i=2*x;i<2*(x+w);i++)Paint(i,j,color);
            }
            void Stroke(int x,int y,int x2,int y2,int r,Color32 color)
            {
                int n=Math.Max(Math.Abs(x-x2),Math.Abs(y-y2))*2;
                for(int i=0;i<=n;i++)Oval(Mathf.RoundToInt(Mathf.Lerp(x,x2,i/(float)n)),Mathf.RoundToInt(Mathf.Lerp(y,y2,i/(float)n)),r,r,color);
            }
            void PlantIcon()
            {
                Color32 ink=C(d.tint);
                Color32 light=Color.Lerp(ink,Color.white,.46f),rim=Color.Lerp(ink,dark,.46f);
                void Plate(int x,int y,int w,int h,Color32 shade)
                {
                    Box(x-2,y-2,w+4,h+4,dark);Box(x,y,w,h,shade);Box(x+1,y+1,w-2,2,light);
                    Box(x+1,y+h-4,w-2,3,rim);
                }
                void Ring(int x,int y,int r,int inner,Color32 shade)
                {
                    Oval(x,y,r+2,r+2,dark);Oval(x,y,r,r,shade);Oval(x,y,inner+2,inner+2,light);
                    Oval(x,y,inner,inner,dark);
                }
                switch(d.shape)
                {
                    case "ruck":
                    int top=d.packWidth==6?8:d.packWidth==5?13:17;
                    Box(24,top-6,16,8,dark);Box(27,top-3,10,4,edge);
                    if(d.packWidth>=5){Plate(6,30,8,21,rim);Plate(50,30,8,21,rim);}
                    Plate(13,top,38,56-top,ink);
                    Plate(12,top,40,13,ink);Box(26,top+6,12,4,rim);
                    Plate(18,34,28,18,rim);Box(19,38,26,2,light);
                    for(int k=0;k<2;k++)
                    {
                        int xx=17+25*k;
                        Box(xx,top,5,54-top,dark);Box(xx+1,top,2,54-top,rim);
                        Box(xx-1,top+11,7,6,edge);Box(xx,top+12,5,3,dark);
                    }
                    if(d.packWidth==6){Plate(9,6,46,8,ink);Box(15,6,4,8,dark);Box(45,6,4,8,dark);}
                    for(int k=0;k<d.packWidth-3;k++)Box(32-(d.packWidth-3)*2+k*4,44,3,5,brass);
                    break;
                case "helmet":
                        Oval(31,29,24,23,dark);Oval(31,29,21,20,ink);
                        Box(6,30,51,4,rim);Box(11,34,40,19,ink);
                        Box(21,34,36,21,dark);Box(34,43,25,14,default);
                        Stroke(18,39,26,54,2,strap);Stroke(26,54,41,46,2,strap);
                        Box(31,29,28,5,light);Box(33,34,24,3,rim);
                        Oval(19,35,4,4,edge);Oval(19,35,2,2,rim);
                        for(int j=0;j<d.grade;j++)Box(18+j*5,21,3,5,brass);
                        break;
                    case "armor":
                        if(d.cut==3){Plate(6,13,14,20,ink);Plate(44,13,14,20,ink);Plate(13,43,38,13,rim);}
                        Plate(16,8,10,16,ink);Plate(38,8,10,16,ink);
                        Plate(13,21,38,d.cut==1?25:31,ink);
                        Box(22,20,20,4,rim);Box(14,30,36,3,rim);
                        Box(21,17,22,10,dark);
                        for(int j=0;j<d.grade;j++)Box(32-d.grade*2+j*4,19,2,5,brass);
                        for(int j=0;j<3;j++)Plate(16+j*12,34,8,d.cut==1?8:13,ink);break;
                    case "bandage":
                        Box(11,22,37,27,rim);Box(16,20,31,25,ink);
                        Oval(46,33,11,14,edge);Oval(45,33,6,9,shade);
                        Oval(15,33,8,13,ink);Box(21,20,6,25,light);
                        Stroke(21,24,13,36,2,edge);Stroke(32,22,23,42,2,light);break;
                    case "splint":
                        Stroke(9,47,44,9,5,rim);Stroke(19,55,54,17,5,rim);
                        Stroke(9,47,44,9,3,ink);Stroke(19,55,54,17,3,ink);
                        for(int j=0;j<3;j++)Stroke(14+j*11,38-j*11,27+j*11,50-j*11,4,edge);break;
                    case "defib":
                        Plate(21,7,22,12,shade);Box(25,10,14,7,dark);
                        Plate(6,16,52,38,ink);Plate(12,21,34,20,dark);
                        Stroke(15,32,21,32,1,Mint);Stroke(21,32,25,26,1,Mint);
                        Stroke(25,26,31,37,1,Mint);Stroke(31,37,36,30,1,Mint);
                        Stroke(36,30,42,30,1,Mint);Oval(52,27,3,3,brass);
                        Oval(52,36,3,3,Mint);Box(11,45,12,4,edge);Box(44,45,9,4,edge);break;
                    case "tools":
                        Stroke(14,50,43,12,5,dark);Stroke(45,50,24,12,5,dark);
                        Stroke(14,50,42,12,3,steel);Stroke(45,50,25,12,3,edge);
                        Stroke(14,50,23,36,4,ink);Stroke(45,50,37,35,4,ink);Ring(32,28,5,2,edge);break;
                    case "key":
                        Stroke(13,50,47,16,6,dark);Stroke(13,49,47,16,4,ink);Ring(14,49,8,4,ink);
                        Ring(46,17,11,6,ink);Stroke(46,17,54,9,5,dark);break;
                    case "case":
                        Plate(12,13,39,36,ink);
                        if(d.key=="measuring"){Ring(29,31,12,6,rim);Box(41,42,17,5,brass);Box(55,40,4,11,edge);}
                        else{Plate(20,21,21,19,black);Box(23,23,14,5,edge);Box(19,50,5,8,steel);Box(37,50,5,8,steel);}break;
                    case "gloves":
                        for(int j=0;j<2;j++)
                        {
                            int x=9+23*j,y=12+6*j;
                            for(int i=0;i<4;i++)Stroke(x+5*i,y+Math.Abs(i-1)*3,x+5*i,y+22,2,ink);
                            Box(x-2,y+14,20,20,ink);Stroke(x+15,y+25,x+21,y+12,3,light);Box(x,y+30,17,8,strap);
                            Box(x+1,y+34,15,2,light);
                        }break;
                    case "jar":
                        Plate(15,13,34,40,ink);Oval(32,14,17,6,edge);Oval(32,14,13,4,shade);
                        Box(16,25,32,18,Paper);Box(20,29,25,4,ink);Box(20,36,16,2,rim);
                        Box(14,50,36,4,steel);break;
                    case "roll":case "ring":case "wheel":
                        int inner=d.shape=="ring"?15:9;
                        Ring(32,36,22,inner,rim);Ring(32,29,22,inner,ink);
                        if(d.shape=="wheel"){Ring(32,29,13,5,steel);Oval(32,29,3,3,edge);}
                        if(d.shape=="roll"){Box(39,44,19,6,ink);Box(42,44,14,1,light);}break;
                    case "clamp":
                        Box(11,10,37,8,ink);Box(10,11,9,41,ink);Box(12,44,35,8,ink);Box(11,11,3,36,light);
                        Box(38,32,6,25,steel);Box(31,30,20,4,edge);Box(30,55,22,3,steel);break;
                    case "nut":
                        Ring(31,32,19,9,ink);
                        for(int i=0;i<6;i++)Oval(31+Mathf.RoundToInt(16*Mathf.Cos(i*1.0472f)),32+Mathf.RoundToInt(16*Mathf.Sin(i*1.0472f)),2,2,dark);break;
                    case "book":case "pane":
                        Plate(16,14,37,39,rim);Plate(11,9,37,39,ink);Box(16,11,2,34,light);
                        if(d.shape=="book"){Box(21,17,22,12,Paper);Box(24,20,16,3,ink);Box(25,49,21,2,edge);}
                        else{Stroke(24,35,40,18,2,light);Stroke(31,36,41,26,1,light);}break;
                    case "disk":case "board":
                        Plate(10,12,43,39,ink);
                        if(d.shape=="disk"){Ring(28,30,14,4,edge);Stroke(45,44,34,32,2,brass);}
                        else{for(int j=0;j<5;j++){Box(11+j*8,17,6,4,edge);Box(13+j*8,42,3,8,brass);}
                            Box(21,25,22,12,black);Box(24,28,10,2,edge);}break;
                    case "panel":case "meter":
                        Plate(8,13,48,38,ink);
                        if(d.shape=="meter"){Box(13,18,38,10,dark);Box(15,19,31,7,Mint);Ring(30,38,8,4,shade);Oval(48,42,3,3,brass);}
                        else for(int i=0;i<6;i++)for(int j=0;j<4;j++)Box(12+i*7,18+j*7,5,5,j==0?edge:black);break;
                    case "gauge":case "valve":
                        Box(28,39,9,18,brass);Ring(32,27,21,15,ink);
                        if(d.shape=="gauge"){Oval(32,27,16,16,Paper);Stroke(32,27,42,16,1,handle);Oval(32,27,4,4,black);}
                        else{Stroke(15,27,49,27,3,ink);Stroke(32,10,32,44,3,ink);Oval(32,27,6,6,steel);}break;
                    case "can":
                        Plate(12,17,39,38,ink);Plate(24,10,22,9,ink);Box(28,12,14,4,dark);
                        Box(12,11,9,7,gold);Stroke(18,26,44,47,2,rim);Stroke(18,47,44,26,2,rim);Box(24,32,14,9,edge);break;
                    case "pipe":case "motor":
                        int radius=d.shape=="motor"?17:10;
                        Box(9,32-radius,43,2*radius,ink);Box(11,35,40,radius-3,rim);Box(11,34-radius,41,3,light);
                        if(d.shape=="motor"){for(int i=0;i<4;i++)Box(13+i*6,16,3,32,shade);Box(13,49,27,5,steel);}
                        Ring(48,32,radius-1,radius/2,ink);break;
                    case "spool":case "band":
                        Plate(18,11,26,42,rim);
                        for(int i=0;i<7;i++)Stroke(17,17+i*5,45,15+i*5,2,i%2==0?ink:light);
                        Box(11,9,40,5,steel);Box(11,49,40,5,steel);Stroke(45,38,55,56,2,ink);break;
                    case "apron":
                        Ring(32,17,10,7,ink);Plate(18,18,28,36,ink);Box(20,34,24,12,rim);Box(20,33,24,2,light);
                        Stroke(18,33,7,45,2,ink);Stroke(45,33,56,45,2,ink);break;
                    case "lock":
                        Ring(32,22,14,9,steel);Plate(14,26,36,28,ink);Oval(32,38,5,5,dark);Box(30,38,4,10,dark);break;
                    case "chain":
                        for(int i=0;i<3;i++){Ring(15+16*i,48-16*i,10,6,ink);if(i>0)Stroke(7+16*i,56-16*i,13+16*i,50-16*i,3,edge);}break;
                    case "brush":
                        Stroke(11,53,35,26,5,ink);Plate(24,13,28,20,edge);Box(25,11,26,13,brass);
                        for(int i=0;i<6;i++)Box(26+i*4,11,1,12,handle);break;
                }
            }
            if(!string.IsNullOrEmpty(d.shape))PlantIcon();
            else switch(d.key)
            {
                case "shift":
                    Stroke(23,31,18,49,8,dark);Stroke(23,31,18,49,6,shade);
                    Box(9,16,47,16,dark);Box(9,17,47,9,shade);Box(10,17,45,2,edge);
                    Box(37,17,17,8,steel);Box(20,28,30,5,strap);
                    Box(14,22,9,3,brass);Box(13,49,13,4,black);
                    for(int k=0;k<3;k++)Box(17-k,35+4*k,9,2,black);
                    break;
                case "inspect":
                    Stroke(36,37,52,54,6,dark);Stroke(37,36,52,52,5,handle);
                    Stroke(39,37,53,51,2,brass);Stroke(43,39,39,43,2,steel);
                    Oval(25,26,20,20,dark);Oval(25,25,19,19,steel);Oval(25,25,16,16,edge);
                    Oval(25,25,14,14,C("294E54"));Oval(26,26,12,12,C("38636A"));
                    Stroke(15,24,17,19,1,Aqua);Stroke(17,19,22,16,1,edge);Oval(31,32,2,2,Aqua);
                    break;
                case "pass":
                    Box(4,14,56,40,dark);Box(6,13,52,37,C("E6DEC0"));
                    Box(6,13,52,9,C("C57A32"));Box(25,15,14,4,dark);
                    Box(11,26,16,18,C("769997"));Oval(19,32,4,4,Paper);
                    Oval(19,41,6,3,Paper);Box(31,26,22,3,black);Box(31,32,14,2,shade);
                    for(int j=0;j<8;j++)Box(31+3*j,38,j%3==0?2:1,7,dark);
                    break;
                case "bearing":
                    Oval(32,35,25,24,dark);Oval(32,33,24,23,shade);
                    Oval(32,30,24,22,edge);Oval(32,30,21,19,steel);Oval(32,30,19,17,dark);
                    for(int j=0;j<10;j++)
                    {
                        float angle=j*Mathf.PI*.2f;
                        int x=32+Mathf.RoundToInt(15*Mathf.Cos(angle)),y=30+Mathf.RoundToInt(13*Mathf.Sin(angle));
                        Oval(x,y,3,3,steel);Oval(x-1,y-1,1,1,Paper);
                    }
                    Oval(32,30,10,9,edge);Oval(32,30,8,7,shade);Oval(32,31,6,6,dark);
                    break;
                case "relayUnit":
                    Box(12,8,40,45,dark);Box(14,9,36,41,C("608A9A"));Box(17,12,29,32,C("263D41"));
                    for(int j=0;j<5;j++)Box(22,19+4*j,17,3,j%2==0?gold:handle);
                    Box(19,14,22,4,edge);Box(19,38,22,4,steel);Box(41,16,3,19,brass);
                    Box(15,11,3,30,C("ADD5DF"));Box(13,46,38,5,black);
                    for(int j=0;j<3;j++)Box(18+j*12,51,5,8,brass);
                    break;
                case "cloth":
                    for(int i=0;i<3;i++)
                    {
                        int y=40-i*10,x=9+(i%2)*4;
                        Box(x,y,43,12,C("633E33"));Box(x,y,42,9,C("BD805B"));Box(x,y,42,3,C("E4AF78"));
                        Box(x+2,y+4,30,2,handle);Box(x+36,y,4,8,C("E0AB74"));
                    }
                    Box(21,19,6,32,brass);Box(21,18,6,4,Paper);
                    break;
                case "fuse":
                    Stroke(17,47,45,19,9,dark);Stroke(17,47,45,19,7,C("4E8085"));
                    Stroke(17,46,46,17,5,C("92CDD0"));Stroke(22,42,42,22,1,handle);
                    for(int j=0;j<2;j++)
                    {
                        int x=13+j*26,y=40-j*26;
                        Stroke(x,y,x+10,y+10,5,shade);Stroke(x-1,y-1,x+8,y+8,4,steel);
                        Stroke(x-2,y-2,x+1,y+1,3,edge);
                    }
                    Stroke(23,36,32,27,1,Paper);
                    break;
                case "lampUnit":
                    Box(17,10,30,9,steel);Box(21,13,22,7,dark);Box(9,17,46,30,black);
                    Box(12,20,40,24,gold);Box(15,22,34,19,C("FFF0BF"));Box(20,25,24,12,Paper);
                    Box(8,27,4,22,handle);Box(52,27,4,22,handle);Box(9,47,46,4,steel);
                    Box(27,50,10,5,shade);Box(15,54,34,3,steel);
                    break;
                case "fasteners":
                    Box(15,15,34,11,shade);Box(20,19,24,7,dark);
                    Box(7,22,50,30,black);Box(9,24,46,25,handle);Box(9,24,46,10,gold);Box(9,35,46,2,dark);
                    for(int j=0;j<2;j++){Box(15+j*28,31,6,11,steel);Box(16+j*28,32,4,5,edge);}
                    Box(24,41,16,5,brass);
                    break;
                case "pouch":
                    Box(13,10,38,46,dark);Box(14,11,36,43,C("3C7772"));Box(17,16,29,34,C("52968B"));
                    Box(14,13,36,8,strap);Box(11,10,42,6,C("A6C9A6"));Box(15,22,35,4,black);
                    Box(25,20,14,9,brass);Box(28,21,8,5,handle);
                    Box(22,35,20,11,strap);Box(25,38,14,2,Paper);Box(25,42,8,1,edge);Box(15,51,34,2,cloth);
                    break;
                case "lamp":
                    Box(24,37,16,16,steel);Box(28,53,8,4,black);
                    Oval(32,24,17,17,dark);Oval(32,24,15,15,brass);
                    Box(24,32,16,8,brass);Oval(31,22,12,12,C("FFE9AD"));
                    Stroke(29,37,26,25,1,handle);Stroke(35,37,38,25,1,handle);Stroke(27,25,37,25,1,handle);
                    Oval(25,17,3,4,Paper);
                    for(int y=42;y<53;y+=4)Stroke(25,y,39,y-1,1,shade);
                    break;
                case "powerCell":
                    Box(19,8,26,13,dark);Box(21,10,22,10,steel);Box(24,13,16,7,dark);
                    Box(11,14,7,8,edge);Box(46,14,7,8,C("E77049"));
                    Box(7,19,50,36,dark);Box(9,24,46,28,shade);Box(6,19,52,7,black);Box(8,20,48,2,steel);
                    Box(10,29,44,19,gold);Box(11,30,42,16,brass);
                    Box(14,36,8,2,dark);Box(42,36,8,2,dark);Box(45,33,2,8,dark);
                    Stroke(34,30,28,38,2,dark);Stroke(28,38,36,36,2,dark);Stroke(36,36,30,45,2,dark);
                    break;
                case "airFilter":
                    Oval(32,50,19,8,dark);Box(13,13,38,37,handle);Oval(32,50,18,6,gold);
                    Box(15,14,34,35,C("FFE4AD"));Oval(32,48,17,5,C("FFE4AD"));
                    for(int i=0;i<9;i++)Box(15+4*i,15,2,37-Math.Abs(i-4),i<2||i>6?handle:gold);
                    Oval(32,16,19,8,handle);Oval(32,13,19,8,C("DF7642"));Oval(32,12,16,6,brass);
                    Oval(32,12,11,4,black);Oval(32,13,9,3,dark);
                    break;
                case "seal":
                    for(int i=0;i<2;i++)
                    {
                        int sx=26+i*12,sy=24+i*14;
                        Oval(sx,sy+3,21,15,dark);Oval(sx,sy,21,14,i==0?steel:gold);
                        Oval(sx,sy,19,12,black);Oval(sx,sy+1,15,10,shade);
                        Oval(sx,sy+1,13,8,dark);Oval(sx,sy+2,11,6,new Color32(0,0,0,0));
                        Stroke(sx-11,sy-10,sx-5,sy-12,1,edge);
                    }
                    break;
                case "bolts":
                case "nails":
                    for(int j=0;j<3;j++)
                    {
                        int x=13+j*13,y=13+j%2*6;
                        Stroke(x,y,x+12,51-j%2*4,2,dark);Stroke(x,y,x+11,49-j%2*4,1,edge);
                        Stroke(x-5,y+1,x+5,y-2,2,steel);Stroke(x-4,y,x+4,y-2,1,edge);
                    }
                    if(d.key=="bolts"){
                        for(int j=0;j<3;j++)
                        {
                            Box(7+j*13,10+j%2*6,13,6,steel);
                            for(int r=0;r<4;r++)Box(19+j*13+r,35+r*4,7,2,shade);
                        }
                        break;
                    }
                    Stroke(48,23,15,52,2,shade);Stroke(48,22,15,51,1,steel);Stroke(44,18,52,26,2,edge);
                    break;
                case "wire":
                    for(int j=2;j>=0;j--)
                    {
                        Oval(32,25+j*6,25,14,handle);Oval(32,25+j*6,24,12,gold);Oval(32,25+j*6,19,10,C("894231"));Oval(32,25+j*6,15,7,dark);
                    }
                    Box(27,34,8,18,strap);Box(28,34,3,14,cloth);Stroke(45,41,57,49,2,handle);Stroke(56,49,60,48,1,brass);
                    break;
                case "tape":
                    Oval(31,39,22,14,C("205C80"));Box(9,24,44,15,C("256A97"));
                    Oval(31,24,22,14,C("64B0DA"));Oval(31,24,13,8,Paper);
                    Oval(31,25,10,6,black);Box(18,36,6,14,C("4098BD"));Box(46,31,13,17,C("4C9BCB"));
                    break;
                case string ammo when ammo.StartsWith("ammo",System.StringComparison.Ordinal):
                    Box(9,22,46,31,handle);Box(10,28,42,22,gold);
                    for(int i=0;i<5;i++){Box(12+i*8,14,6,15,shade);Oval(15+i*8,15,3,3,brass);Box(12+i*8,20,6,10,brass);}
                    Box(10,35,43,10,black);
                    int code=ammo.Length>4 && char.IsDigit(ammo[4])?ammo[4]-'0':1;
                    for(int k=0;k<code;k++)Box(14+k*7,37,5,6,ammo.EndsWith("ap",System.StringComparison.Ordinal)?Amber:Paper);
                    break;
                case "vest":
                    Box(15,7,11,23,cloth);Box(38,7,11,23,cloth);Box(11,24,42,31,strap);
                    Box(16,19,32,31,cloth);Box(23,22,18,8,dark);Box(26,25,12,2,edge);
                    for(int i=0;i<3;i++){Box(14+13*i,35,10,15,strap);Box(14+13*i,35,10,4,steel);}
                    break;
                case "aid":
                    Box(22,9,20,11,steel);Box(25,12,14,7,dark);Box(9,17,46,36,strap);Box(10,18,44,31,C("AE493B"));
                    Box(12,20,40,3,Salmon);Box(28,24,8,21,Paper);Box(21,31,22,7,Paper);
                    break;
                case "parcel":
                    Box(6,13,52,39,handle);Box(7,15,50,34,gold);Box(7,27,50,4,black);
                    Box(15,13,5,39,black);Box(44,13,5,39,black);
                    Box(24,23,16,17,Paper);Box(30,25,4,8,handle);Box(30,35,4,3,handle);
                    break;
                case "metal":
                    Stroke(12,42,51,19,6,shade);Stroke(13,37,49,16,3,steel);
                    Stroke(12,19,48,48,5,handle);Stroke(12,16,49,45,3,gold);
                    Oval(24,42,11,11,steel);Oval(24,42,5,5,black);
                    break;
                default:
                    if(d.slot==0)
                    {
                        Box(4,24,51,7,shade);Box(18,23,21,11,steel);Box(40,25,20,4,edge);
                        Box(7,25,10,10,handle);Box(5,24,4,14,gold);Box(21,32,5,11,black);Box(30,33,7,12,strap);
                        Box(21,18,12,5,dark);Box(24,19,5,3,Aqua);Box(39,24,12,5,gold);
                    }
                    else if(d.slot==3 || d.slot==7)
                    {
                        Box(14,36,36,13,shade);Box(18,26,27,14,steel);
                        Oval(28,27,16,16,black);Oval(28,27,13,13,steel);Oval(28,27,10,10,C("345D68"));Oval(25,24,4,3,Aqua);
                    }
                    else if(d.slot==4)
                    {
                        Box(22,9,20,44,shade);Box(24,11,5,36,steel);Box(20,46,24,7,dark);Box(22,13,20,5,brass);
                        for(int i=0;i<4;i++)Box(32,22+6*i,8,3,black);
                    }
                    else if(d.slot==8)
                    {
                        Box(11,12,41,41,C(d.key=="sand"?"D6AF77":d.key=="pine"?"647862":d.key=="coal"?"566266":"E2E7DA"));
                        Box(11,40,41,12,shade);Oval(20,46,3,3,Paper);
                    }
                    else
                    {
                        Box(9,22,46,20,shade);Box(10,23,43,4,steel);Box(14,29,37,8,black);
                        for(int i=0;i<4;i++)Box(18+i*7,22,3,18,gold);
                    }
                    break;
            }
            var tex=new Texture2D(side,side,TextureFormat.RGBA32,true){name=d.name,filterMode=FilterMode.Trilinear};
            tex.SetPixels32(pixels);tex.Apply(true,true);symbols.Add(cacheKey,tex);
            return tex;
        }
        void Icon(float cx,float cy,float size,StockKind kind,bool turned=false)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var rect=new Rect(cx-size*.5f,cy-size*.5f,size,size);
            if(window!=Window.Pack || windowScale<=0){GUI.DrawTexture(rect,Symbol(kind,turned));return;}
            if(!ClipPack(rect,out var visible))return;
            // Keep the scroll view's clip transform intact. Partial cells use the matching part of the texture.
            var clipped=new Rect(visible.position/windowScale-windowOrigin-packLocalOffset,visible.size/windowScale);
            var uv=new Rect((clipped.x-rect.x)/size,(rect.yMax-clipped.yMax)/size,clipped.width/size,clipped.height/size);
            GUI.DrawTextureWithTexCoords(clipped,Symbol(kind,turned),uv);
            var drawn=new Rect((clipped.position+windowOrigin+packLocalOffset)*windowScale,clipped.size*windowScale);
            PackIcons.Add(drawn);
            if(drawn.xMin<PackViewport.xMin-.01f || drawn.yMin<PackViewport.yMin-.01f ||
                drawn.xMax>PackViewport.xMax+.01f || drawn.yMax>PackViewport.yMax+.01f)PackIconOverflow++;
        }
    }
}
