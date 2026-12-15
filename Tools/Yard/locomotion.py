"""Bake original movement clips against the imported Worker skeleton, without editing its mesh."""
import bpy
import math
from pathlib import Path
from mathutils import Vector, Quaternion

ROOT=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'.local/yard-art/Worker.blend'))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
rig.animation_data_clear()
rig.animation_data_create()
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a,do_unlink=True)
bones={b.name.split(':')[-1]:b for b in rig.pose.bones}
X=Vector((1,0,0))
Y=Vector((0,1,0))
Z=Vector((0,0,1))

def angle(degrees,axis=X):
    return Quaternion(axis, math.radians(degrees))
def bind(key):
    return bones[key].bone.head_local.copy()
def normal(v):
    return Vector(v).normalized()

def sample(mode,t):
    prone=mode in ('prone','crawl')
    squat=mode=='lower'
    amount=t*t*(3-2*t) if squat else 1
    jumping=mode=='jump'
    walking=mode in ('sneak','crawl')
    phase=math.tau*t
    lift=math.sin(math.pi*t)
    breath=.5-.5*math.cos(phase)
    bounce=abs(math.cos(phase)) if walking else breath*.16
    rot={}
    heads={}
    def pose(name,q):
        parent=bones[name].parent
        if parent:
            p=parent.name.split(':')[-1]
            heads[name]=heads[p]+rot[p]@(bind(name)-bind(p))
        rot[name]=q

    # Rear foot and front foot alternate contact. Root travel belongs to the server.
    if prone:
        hips=Vector((.028*math.sin(phase) if walking else 0,.015,.216+.023*bounce))
        pelvis=82
        torso=84-4*bounce
        neck=57
        head=12+1.8*bounce
    elif jumping:
        hips=Vector((.014*lift,.013,.95-.082*lift))
        pelvis=6+4*lift
        torso=9+11*lift
        neck=12
        head=2
    elif mode=='land':
        hips=Vector((0,.052*lift,.91-.164*lift))
        pelvis=5+16*lift
        torso=6+23*lift
        neck=8+7*lift
        head=3+6*lift
    else:
        hips=Vector((.029*math.cos(phase) if walking else 0,-.011+.144*amount,.941-.401*amount+.044*bounce))
        if walking:
            hips.y=.10
            hips.z=.594+.025*bounce
        pelvis=10*amount
        torso=(29-3*bounce)*amount
        neck=15*amount
        head=3*amount
    heads['Hips']=hips
    pose('Hips',angle(pelvis))
    twist=angle((4*math.sin(phase) if walking else 1.5*breath),Z)
    for bone in ('Spine','Spine1','Spine2'):
        pose(bone,twist@angle(torso))
    pose('Neck',angle(neck))
    pose('Head',angle(head))
    pose('HeadTop_End',angle(head))
    for s,side in [(1,'Left'),(-1,'Right')]:
        def joint(part,q):
            pose(side+part,q)
        # A near-linear planted half-cycle matches the speed of the character root.
        swing=s*(.25*math.cos(phase)+.75*(1-2*math.acos(math.cos(phase))/math.pi))
        single=s*math.sin(phase)
        hip=hips+rot['Hips']@(bind(side+'UpLeg')-bind('Hips'))
        if prone:
            bend=(1+s*math.sin(phase))*.5 if walking else (.11 if s==1 else .32)
            thigh=normal((s*(.16+.69*bend),.99-.23*bend,-.31))
            knee=hip+thigh*(bind(side+'Leg')-bind(side+'UpLeg')).length
            r=(bind(side+'Foot')-bind(side+'Leg')).length
            dx=-s*.093
            dz=.182+.047*bend-knee.z
            shin=normal((dx,math.sqrt(r*r-dx*dx-dz*dz),dz))
            foot=angle(90+6*bend)
        elif jumping:
            thigh=normal((s*.17,-.22-(1.36 if s<0 else .62)*lift,-1+(.96 if s<0 else .31)*lift))
            shin=normal((-s*.04,.19+.89*lift,-1+.22*lift))
            foot=angle(8+28*lift)
        else:
            if mode=='land':
                ankle=Vector((s*.111,.005+s*.058,.133))
                foot=angle(0)
            else:
                foot_lift=max(0,single) if walking else 0
                ankle=Vector((s*(.086+.082*amount),.09+.229*swing if walking else .005+(.052+s*.089)*amount,.133+.072*foot_lift))
                foot=angle(12*foot_lift)
            lower=bind(side+'Leg')
            a=(lower-bind(side+'UpLeg')).length
            b=(bind(side+'Foot')-lower).length
            axis=(ankle-hip).normalized()
            d=min(a+b-.0002,(ankle-hip).length)
            hint=Vector((s*.27,-1,0))
            bend=(hint-axis*hint.dot(axis)).normalized()
            h=(d*d+a*a-b*b)/(2*d)
            knee=hip+axis*h+bend*math.sqrt(max(0,a*a-h*h))
            thigh=(knee-hip).normalized()
            shin=(ankle-knee).normalized()
        joint('UpLeg',(bind(side+'Leg')-bind(side+'UpLeg')).normalized().rotation_difference(thigh))
        joint('Leg',(bind(side+'Foot')-bind(side+'Leg')).normalized().rotation_difference(shin))
        for part in ('Foot','ToeBase','Toe_End'):
            joint(part,foot)
        joint('Shoulder',rot['Spine2'])
        if prone:
            press=.5+.5*single if walking else .25
            arm=(s*(.505-.24*press),-.135-.79*press,-.88+.13*press)
            fore=(-s*.36,-.94,.12+.23*(1-press))
        elif jumping or mode=='land':
            arm=(s*(.28+.68*lift),s*.35*lift,-.85)
            fore=(s*.13,-.65,-.47+.78*lift)
        else:
            reach=swing if walking else s*.18
            arm=(s*(.24+.10*amount),(.08+.59*reach)*amount,-.95)
            fore=(s*.028,-.28-.72*amount,-1+(.87-.35*reach)*amount)
        for part,direction in [('Arm',arm),('ForeArm',fore),('Hand',fore)]:
            q=(X*s).rotation_difference(normal(direction))
            if part=='Hand':q=Quaternion(normal(direction),-s*1.09)@q
            joint(part,q)
    return hips,rot

def smooth(a,b,t):
    v=max(0,min(1,(t-a)/(b-a)))
    return v*v*(3-2*v)

def brace(hips,pose,t):
    # Reach down from the shoulders, take the weight on the gloves, then
    # lower onto the forearms. Reverse the same support arc to get back up.
    def position(key):
        if key=='Hips':return hips
        parent=bones[key].parent.name.split(':')[-1]
        return position(parent)+pose[parent]@(bind(key)-bind(parent))
    for sign,side in [(1,'Left'),(-1,'Right')]:
        load=smooth(.12,.52 if sign==1 else .59,t)*(1-smooth(.756,.99,t))
        if load<=0:continue
        upper,lower,hand=[side+part for part in ('Arm','ForeArm','Hand')]
        shoulder=position(upper)
        a=(bind(lower)-bind(upper)).length
        b=(bind(hand)-bind(lower)).length
        # A small stagger keeps the hands from moving as one rigid pair.
        wrist=Vector((sign*.307,-.523-.026*sign,.056))
        axis=(wrist-shoulder).normalized()
        length=min((wrist-shoulder).length,a+b-.002)
        hint=Vector((sign*.65,.97,-.31))
        bend=(hint-axis*hint.dot(axis)).normalized()
        along=(length*length+a*a-b*b)/(2*length)
        elbow=axis*along+bend*math.sqrt(max(0,a*a-along*along))
        fingers=normal((-sign*.14,-1,-.79*(1-smooth(.58,.725,t))))
        for key,direction in [(upper,elbow.normalized()),(lower,(axis*length-elbow).normalized()),(hand,fingers)]:
            target=(sign*X).rotation_difference(direction)
            if key==hand:target=Quaternion(direction,-sign*1.09)@target
            pose[key]=pose[key].slerp(target,load)

def kneel(t):
    # Rotate each thigh through the downward arc, never across the pelvis.
    # The knees support the body first. As the leg unfolds, the shoe rolls
    # onto the toe and the ankle follows the shoe's actual lowest vertex.
    start,src=sample('crouch',0)
    end,dst=sample('prone',0)
    w=smooth(0,1,t)
    hips=start.lerp(end,w)
    hips.y-=.098*math.sin(math.pi*t)
    out={}
    for k in src:
        a=smooth(0,.84,t) if 'Arm' in k or 'Hand' in k or k.startswith('Spine') else w
        out[k]=src[k].slerp(dst[k],a)
    heel=(out['Hips']@(bind('LeftUpLeg')-bind('Hips'))).z
    # Stabilize both knees while the wrists reach the ground.
    paths=[]
    for sign,side in [(1,'Left'),(-1,'Right')]:
        u=side+'UpLeg'
        l=side+'Leg'
        f=side+'Foot'
        upper=bind(l)-bind(u)
        lower=bind(f)-bind(l)
        a,b=src[u]@upper,dst[u]@upper
        rate=smooth(0 if sign==1 else .075,.925 if sign==1 else 1,t)
        pitch=math.atan2(a.y,-a.z)*(1-rate)+math.atan2(b.y,-b.z)*rate
        dx=a.x*(1-rate)+b.x*rate+sign*.046*math.sin(math.pi*rate)
        r=math.sqrt(upper.length_squared-dx*dx)
        direction=Vector((dx,math.sin(pitch)*r,-math.cos(pitch)*r))
        hips.z=max(hips.z,.098-heel-direction.z)
        paths.append((side,upper,lower,direction,rate))
    for side,upper,lower,direction,rate in paths:
        f=side+'Foot'
        l=side+'Leg'
        u=side+'UpLeg'
        out[u]=upper.normalized().rotation_difference(direction.normalized())
        knee=hips+out['Hips']@(bind(u)-bind('Hips'))+direction
        delta=(src[l]@lower).lerp(dst[l]@lower,rate)
        out[f]=src[f].slerp(dst[f],rate)
        out[side+'ToeBase']=out[side+'Toe_End']=out[f].copy()
        roll=math.radians(90*rate)
        ankle=.133*math.cos(roll)+.177*math.sin(roll)+.01*math.sin(math.pi*rate)
        ankle+=(bind(f).z-.133)*(1-rate)
        target=end+dst['Hips']@(bind(u)-bind('Hips'))+dst[u]@upper+dst[l]@lower
        ankle+=(target.z-.177)*rate
        dx=delta.x
        radius=math.sqrt(max(0,lower.length_squared-dx*dx))
        dz=max(-radius,min(radius,ankle-knee.z))
        dy=math.sqrt(max(0,radius*radius-dz*dz))
        out[l]=lower.normalized().rotation_difference(normal((dx,dy,dz)))
    brace(hips,out,t)
    return hips,out

def bake(name,frames):
    action=bpy.data.actions.new(name)
    action.use_fake_user=True
    rig.animation_data.action=action
    previous={}
    for frame in range(frames+1):
        bpy.context.scene.frame_set(frame)
        t=frame/frames
        if name in ('lie','rise','lieFull','riseFull'):
            alpha=t if name.startswith('lie') else 1-t
            if name.endswith('Full'):
                p=alpha*frames
                hips,rotations=sample('lower',p/9) if p<9 else kneel((p-9)/(frames-9))
            else:
                hips,rotations=kneel(alpha)
        elif name in ('lower','stand'):
            hips,rotations=sample('lower',t if name=='lower' else 1-t)
        else:
            hips,rotations=sample(name,t)
        for key,world in rotations.items():
            bone=bones[key]
            bone.rotation_mode='QUATERNION'
            basis=bone.bone.matrix_local.to_quaternion()
            parent=rotations[bone.parent.name.split(':')[-1]] if bone.parent else Quaternion()
            local=basis.inverted()@parent.inverted()@world@basis
            if key in previous and previous[key].dot(local)<0:local.negate()
            previous[key]=local.copy()
            bone.rotation_quaternion=local
            bone.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=key)
            if key=='Hips':
                bone.location=basis.inverted()@(hips-bind(key))
                bone.keyframe_insert(data_path='location',frame=frame,group=key)
    print('Clip',name,tuple(action.frame_range))

for name,frames in [('crouch',90),('sneak',22),('prone',96),('crawl',32),
                    ('jump',19),('land',7),('lie',21),('rise',21),('lower',9),('stand',9),
                    ('lieFull',30),('riseFull',30)]:
    bake(name,frames)
bpy.context.scene.frame_set(0)
rig.animation_data.action=bpy.data.actions['crouch']
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'.local/yard-art/Locomotion.blend'),compress=True)
bpy.ops.export_scene.fbx(filepath=str(ROOT/'UnityYard/Assets/Sdvig/Art/Models/Locomotion.fbx'),
    # Keep a mesh sibling. Unity strips the Armature path on a skeleton-only import.
    object_types={'ARMATURE','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    axis_forward='-Z',axis_up='Y',path_mode='STRIP',add_leaf_bones=False,
    bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0.0)
