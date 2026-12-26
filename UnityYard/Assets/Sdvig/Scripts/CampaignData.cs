using System;
using UnityEngine;

namespace Sdvig.Yard
{

    // Wire types mirror Server/Messages.cs. Large static sectors arrive once per entry,
    // while the dynamic frame contains only the actors and objects that may change.
#pragma warning disable 0649
    internal static class CampaignData
    {
        [Serializable] public class KeyName { public string key,name,effect,hint,source,sample; public int id,slot,parent,level,wins; public bool optional; }
        [Serializable] public class Branch : KeyName { public KeyName[] skills; }
        [Serializable] public class Pair { public string first,second,effect; }
        [Serializable] public class Catalog
        {
            public KeyName[] slots,modules,variants,perks;
            public StockKind[] goods;
            public int[] packLimits;
            public Recipe[] recipes;
            public Offer[] offers;
            public Merchant[] merchants;
            public Practice[] practice;
            public Assignment[] assignments;
            public Branch[] branches;
            public Pair[] pairs;
            public int levels,common,limit;
            public float clearance,reach,pairDistance;
        }
        [Serializable] public class Part
        {
            public int wear;
            public int id,angle,tilt,turn;
            public float x,y,z;
            public string kind;
            public Part Copy() => (Part)MemberwiseClone();
        }
        [Serializable] public class Bond { public int first,second,rule; }
        [Serializable] public class Plan { public string author,title; public int id; public Part[] parts; }
        [Serializable] public class Fit { public int slot; public string key,reason; public string[] preview; public Specs stats; }
        [Serializable] public class Specs { public string family; public int vertical,horizontal,volleyDamage,delay,readyMs,fieldOfView,magazine,rays,armor,repairs,repair,mobility,pickup,saved,haul; public float reloadTime; public Model model; }
        [Serializable] public class Model { public float tip,back,front,scale,side,drop,depth; public bool shotgun; }
        [Serializable] public class Outfit { public bool foreman,jacket,backpack; public int credits; }
        [Serializable] public class Progress { public string perk; public int points,wins,fan,focus; }
        [Serializable] public class Ingredient { public string key; public int qty; }
        [Serializable] public class Batch { public string key; public int qty; public float left; }
        [Serializable] public class Recipe { public int seconds; public string key,name,effect; public Ingredient[] needs; public int cost; public bool project; }
        [Serializable] public class SupplyList { public string key,name; public Ingredient[] needs; public int missingCost; }
        [Serializable] public class Offer { public int qty,price,trader,limit,trust; public string key,code; public Ingredient[] needs; }
        [Serializable] public class Objective { public string label,@event,issuer; public int target,done; public bool active; }
        [Serializable] public class Merchant { public string name,role; public Objective[] jobs; }
        [Serializable] public class Effects { public float search,heal; public int capacityBonus; }
        [Serializable] public class Practice { public string name,action,effect; public int[] marks; }
        [Serializable] public class Assignment { public string name; public int reward; public Objective[] steps; }
        [Serializable] public class TradeLot { public string key,code,orderSource,orderReason; public int id,price,left,rank,qty,quality,extra,stock,limit; public bool open,orderable; public Ingredient[] needs; }
        [Serializable] public class Side
        {
            public int[] ties;
            public long budget;
            public int paperGain,paperLoss,paperChange,paperReward;
            public string name,title,interest,level,label;
            public int score,stage,done,demand,target,reward;
            public bool active;
            public TradeLot[] offers,bids;
        }
        [Serializable] public class AirOrder { public int serial,normal,ordered,value; public bool accepted; }
        [Serializable] public class Relations { public int papers,supply; public Side[] contacts; public AirOrder airOrder; }
        [Serializable] public class Contact { public int trust,done; public bool active; }
        [Serializable] public class ShiftOrder { public int chapter,step,done; public string last; }
        [Serializable] public class Trip
        {
            public int contracts;
            public long contractPay;
            public int sector,cargo,bonus,saved,lost,parcel,rescues,seconds;
            public string goal,outcome,exit,sample;
            public bool complete,lostParcel;
            public Ingredient[] kept,lostItems,personal,returned;
        }
        [Serializable] public class Condition { public int[] zones; public int state,bleeding; public bool revived; }
        [Serializable] public class StashCase { public int id; public string key; public Find[] items; }
        [Serializable] public class OfflinePayment { public int contract,amount; }
        [Serializable] public class DistrictReward { public int id; public Ingredient[] options; }
        [Serializable] public class SettlementBriefing { public int job; public string title,text; }
        [Serializable] public class Member
        {
            public Garment04[] clothes;
            public OfflinePayment[] offlinePayments;
            public DistrictReward[] districtRewards;
            public StashCase[] cases;
            public long wallet,delivered;
            public Condition body;
            public int[] report;
            public int fee,lastState;
            public int cut,helmet;
            public string title;
            public int id,zone,hubDesk,maxAmmo,maxShield,maxRepairs,broughtBack,packWidth,protectedCargo;
            public float speed,reloadTime;
            public string name;
            public Part[] gear,pack;
            public int[] accepted;
            public KeyName[] ranks;
            public Progress progress;
            public Trip lastTrip;
            public Outfit outfit;
            public bool armored,pouch;
            public Specs stats,kit;
            public Model model;
        }
        [Serializable] public class GaragePart { public string key; public int qty,paid; }
        [Serializable] public class GarageProject
        {
            public int level,revision,paid,price,spaces;
            public GaragePart[] parts;
        }
        [Serializable] public class Route
        {
            public GarageProject garage;
            public bool credited;
            public int requiredGarage;
            public int id,price,width,depth,trust,rank,zone;
            public int[] links;
            public string name,shop;
            public bool open,job;
        }
        [Serializable] public class Crossing : Point { public int side; }
        [Serializable] public class EarlyLine { public string code; public int id,qty,price,left; public bool shared; }
        [Serializable] public class EarlyRequest
        {
            public string action,op,token,key,purpose;
            public int shop,id,qty,wallet,cash,priority;
            public bool shared;
            public EarlyLine[] lines;
        }
        [Serializable] public class EarlyQuote
        {
            public string op,token,error;
            public long buy,sell; public int qty,wear,quality,personalFree,sharedFree;
            public long wallet,cash;
            public bool done;
            public EarlyLine[] lines;
        }
        [Serializable] public class EarlyOrder { public bool searching,refundOnly,canRetry,canSearch; public int id,shop,price,advance,credit,due; public string key,status,reason,source; }
        [Serializable] public class EarlyNeed { public string key,purpose; public int qty,priority,missing; public bool shared; }
        [Serializable] public class EarlyProject
        {
            public string key,name;
            public int price,paid,level,revision,seconds;
            public bool near,ready;
            public GaragePart[] parts;
        }
        [Serializable] public class Early
        {
            public bool vendor,workshop;
            public EarlyQuote quote;
            public EarlyOrder[] orders;
            public EarlyNeed[] needs;
            public EarlyProject[] projects;
            public int durability;
        }
        [Serializable] public class Circuit08 { public string key,name,reason; public int kw,order; public bool on; }
        [Serializable] public class Full08
        {
            public double minutes,charge,capacity,available,solarKw;
            public int level,load,workshop;
            public bool paused,battery,grid,solar,water,canSwitch;
            public Circuit08[] rooms;
        }
        [Serializable] public class State
        {
            public Full08 full08;
            public Early early;
            public Member me;
            public Quotes quotes;
            public RivalGear[] visitors;
            public Member[] team;
            public Sector[] missions;
            public Route[] routes;
            public SettlementBriefing settlementBriefing;
            public Batch making;
            public int difficulty;
            public bool manual,keepGear;
            public long balance;
            public int baseLevel,upgradeCost,revision,rackRevision;
            public Part[] bench,rack;
            public Specs specs,rackStats;
            public Bond[] bonds;
            public Fit[] fittings;
            public Plan[] library;
            public string[] research,log,projects;
            public SupplyList orderList;
            public Effects effects;
            public Contact[] contacts;
            public Objective[] factionJobs;
            public Relations factions;
            public int[] totals,suppliesLeft;
            public ShiftOrder orders;
            public Ticket duty;
        }
        [Serializable] public class Ticket
        {
            public int serial,qty,reward,have;
            public string key,name;
            public bool paid;
        }
        [Serializable] public class Point
        {
            public float x,y,z;
            public int id,display,risk;
            public string name,kind;
            public Vector3 Pos => new Vector3(x,y,-z);
        }
        [Serializable] public class Block : Point { public float w,d,h,angle; public bool crate; public string prop; public int line,gate; }
        [Serializable] public class Opening : Point { public int a,b,release; public float span; public bool vertical; }
        [Serializable] public class Bay : Point { public Point[] points; }
        [Serializable] public class RectXZ
        {
            public float x1,z1,x2,z2,y,from,to,height;
            public string kind;
            public bool alongX,exterior;
            public bool Contains(float x,float z) => x>=x1 && x<x2 && z>=z1 && z<z2;
        }
        [Serializable] public class Hill : Point { public float rise,rx,rz; }
        [Serializable] public class Lane
        {
            public string kind;
            public float width;
            public Point[] nodes;
        }
        [Serializable] public class District
        {
            public int offsetX,offsetZ;
            public RectXZ[] decks,stairs,buildings,roads;
            public Hill[] hills;
            public Lane[] trails;
        }
        [Serializable] public class Panel { public int inlet,outlet; public int[] cells,revisions,path; }
        [Serializable] public class Line : Point { public int room; public bool running,ready; public Panel panel; }
        [Serializable] public class LineChange { public int id; public Line[] lines; }
        [Serializable] public class Outing { public Point panel,exit,stop,lift; public bool unlocked,claimed,available,freeLift,airService; public int seconds,cycle,value; }
        [Serializable] public class Flight : Point { public int box; public float left,duration; public bool freight; }
        [Serializable] public class RivalGear { public int id,cut,helmet,packWidth; public float reloadTime; public Part[] gear; public Model model; }
        [Serializable] public class Extraction : Point { public float radius; }
        [Serializable] public class SettlementPoint
        {
            public string id,kind,via;
            public float x,z;
        }
        [Serializable] public class SettlementSite
        {
            public string layoutHash,scenario;
            public SettlementPoint[] points;
        }
        [Serializable] public class Sector
        {
            public int id,seed,required,reward,count,members,exitBonus,region;
            public Crossing[] crossings;
            public Extraction[] exits;
            public bool AutoExit=>exits!=null && exits.Length>0;
            public bool participated;
            public string goal,theme;
            public float width,depth,startX,startZ,yaw,pitch;
            public bool supported;
            public Block[] blocks;
            public Bay[] bays;
            public Opening[] passages;
            public Point[] lost;
            public District district;
            public SettlementSite settlement;
            [NonSerialized] public Bounds[] settlementShelters;
            public Outing outing;
            public Line[] lines;
            public RivalGear rivals;
            public RivalGear[] uniforms;
        }
        [Serializable] public class Drop : Point { public string sample; public int value; public bool manual; }
        [Serializable] public class Work { public string verb,label; public int id; public float duration,left; }
        [Serializable] public class Shot { public int hits,count,damage; }
        [Serializable] public class Actor : Point
        {
            public int ack,stance,dragging;
            public Condition body;
            public bool air;
            public float speed;
            public float yaw,pitch,down,shield,reload,aimDepth;
            public int cargo,health,kits,slots,used,bagRevision,ammo,reserve,repairs,score,shots,hits,nearLine,nearGate,exit,zone,maxShield,maxAmmo;
            public string sample;
            public Work action,prompt;
            public bool parcel,moving;
            public Shot lastShot;
        }
        [Serializable] public class Crew { public Partner[] active; }
        [Serializable] public class Partner : Point { public bool down,parcel; public int zone,ammo,maxAmmo,health,shield,maxShield,cargo; }
        [Serializable] public class Target : Point { public bool down; public string chief; public int hp,maxHp; public Pose rival; public float charge; }
        [Serializable] public class PatrolGear { public int weapon,integrity,pack,special; }
        [Serializable] public class Pose { public PatrolGear gear; public string persistentId; public bool surrendered; public string mode,reaction; public int team,place,sequence; public float gesture,speed,retired,yaw,pitch,phase,reload; public int shots,ammo,surrenderCache; }
        [Serializable] public class Mark : Point { public float tx,ty,tz; public int owner; public bool hit,red,final,silent; }
        [Serializable] public class Frame
        {
            public int id,count;
            public bool complete,reuseCaches;
            public float time;
            public int[] openGates;
            public Actor[] players;
            public Target[] targets;
            public Line[] lines;
            public Outing outing;
            public Flight air;
            public Drop[] drops;
            public Point[] bolts,caches;
            public Mark[] beams;
        }
        [Serializable] public class Signal { public string message,tone; public Part part; public int id; }
        [Serializable] public class Keys { public int zone,seq; public float forward,right,yaw,pitch,verticalFov,aspect,viewYaw,viewPitch; public bool fire,run,camera; }
        [Serializable] public class InputPacket { public string type="input"; public Keys input=new Keys(); }
        [Serializable] public class StockKind { public bool quest,benchOnly; public string key,name,hint,area,shape,tint; public int w,h,cap,value,slot,grams,grade,cut,packWidth; }
        [Serializable] public class StoredPiece { public string key; public int integrity,ceiling; }
        [Serializable] public class Find : InventoryItem04
        {
            // The server permits one nested pack. A finite wire type avoids JsonUtility
            // walking a recursive schema before it even reads the packet.
            public InventoryItem04[] children;
            [NonSerialized] public Find[] content04;
        }
        [Serializable] public class InventoryItem04
        {
            public StoredPiece[] stored;
            public bool known;
            public int width,height;
            public string shape;
            public int dirt,wet,estimate,appearance,estimateMin,estimateMax;
            public int storageValue;
            public bool construction,crafting;
            public string caliber;
            public string tint;
            public Specs profile;
            public string key;
            public int[] links;
            public int id,qty,row,col,loaded,grams,price,special,origin;
            public bool turned,issued,brought;
            public int integrity,ceiling,service,trips;
            public string title,source,platform;
            public string returnTo;
            public bool Sealed=>!string.IsNullOrEmpty(returnTo);
            public Part[] parts;
        }
        [Serializable] public class Carry
        {
            public int gear,backpack,vest,pouch,worn,packed,total,limit,penalty;
        }
        [Serializable] public class CareEntry04
        {
            public int area,item,before,after,injury;
            public int[] related;
            public long tick;
            public double minutes;
            public bool bleeding,timed;
            public string supply,kind;
        }
        [Serializable] public class Patient04 { public int id,state,supplyId; public bool bleeding,canHelp,known; public string name,action,reason; public float duration; public int[] zones; }
        [Serializable] public class Treatment04 { public int item,area,after; public bool stopsBleeding; public string supply; public float duration; }
        [Serializable] public class Reserve04 { public int col,row,width,height; public string category; }
        [Serializable] public class Garment04 { public string key; public int integrity,dirt,wet; }
        [Serializable] public class GearSlot04 { public string key; public int item; }
        [Serializable] public class SearchSection04 { public string key,title; public int elapsed,ticks,hidden; public int[] items; }
        [Serializable] public class Winner04 { public int item,cell; public string name,section; }
        [Serializable] public class SearchState04
        {
            public bool open,lid,taking;
            public string active,sound;
            public int soundId;
            public SearchSection04[] sections;
            public Winner04[] winners;
        }
        [Serializable] public class Stock
        {
            public CareEntry04[] treatmentHistory;
            public Patient04 partner;
            public Treatment04[] treatments;
            public Reserve04[] reserves;
            public int[] quick,pinned,packRemainder;
            public int packOccupancy,packPreviewItem;
            public GearSlot04[] slots;
            public Find[] carriers,sorted;
            public Find secureItem;
            public SearchState04 search;
            public int zone,rev,ver,box,width,height,wearing,vest,loaded,pouch,secured,hidden,risk,loan;
            public int activeSlot;
            public bool standbyLoan;
            public Find chest,head,tool,standby,ruck;
            public bool searching,deposit;
            public Carry load;
            public string title;
            public int[] equippedLinks,loanLinks;
            public Find[] bag,items,personal,returns;
            public int stashLevel,warehouseLevel;
            public Storage05 storage;
            public Find[] commonReturns;
            public Coop05 coop;
        }
        [Serializable] public class Quotes { public Quote personal,shared; }
        [Serializable] public class Quote
        {
            public int cost,replacement,sale,weight,used,limit,sourceId,bag,ver,revision,rank;
            public string[] @private,shared,missing;
            public string reason;
        }
        [Serializable] public class Transfer
        {
            public int item,other,box,ver,slot=-1,col=-1,row=-1,quantity;
            public bool flip;
            public string code;
        }
        [Serializable] public class Request
        {
            public int id,rev,line,tile=-1,gate;
            public string type,text;
            public Transfer stock;
            public bool take,modern;
            public Part[] parts;
            public Part pointer;
        }
    }
#pragma warning restore 0649
}
