# Builds, paints and exports the tank. Blender 5.3:
#   Blender -b --python Tools/make_tank.py -- <output folder>
import bpy, bmesh, math, random, sys
from mathutils import Vector, Matrix
random.seed(4)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; col=sc.collection
PART=dict(turret=1,era2=1,fit=1,lens=1,mg=1,packs=1,gun=2,bore=2)
def obj(name,bm,mat,bevel=0.0,smooth=True,seg=2):
    me=bpy.data.meshes.new(name); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free()
    o=bpy.data.objects.new(name,me); col.objects.link(o); me.materials.append(mat)
    if smooth:
        for p in me.polygons: p.use_smooth=True
        me.set_sharp_from_angle(angle=math.radians(32))
    if False:
        b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=seg; b.limit_method='ANGLE'; b.angle_limit=math.radians(28); b.harden_normals=True
    o['part']=PART.get(name,0); return o
def box(bm,c,s,rot=None):
    m=Matrix.Translation(c)@(rot.to_4x4() if rot else Matrix())@Matrix.Diagonal((*s,1)); bmesh.ops.create_cube(bm,size=1,matrix=m)
def cyl(bm,a,b,r1,r2=None,n=24):
    a,b=Vector(a),Vector(b); d=b-a; m=Matrix.Translation((a+b)/2)@d.to_track_quat('Z','Y').to_matrix().to_4x4()
    bmesh.ops.create_cone(bm,cap_ends=True,segments=n,radius1=r1,radius2=r1 if r2 is None else r2,depth=d.length,matrix=m)
def loft(bm,rings):
    vs=[[bm.verts.new(p) for p in r] for r in rings]; n=len(rings[0])
    for a,b in zip(vs,vs[1:]):
        for i in range(n): bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i]))
    bm.faces.new(vs[0][::-1]); bm.faces.new(vs[-1])
def E(x=0,y=0,z=0):
    from mathutils import Euler
    return Euler((math.radians(x),math.radians(y),math.radians(z))).to_matrix()
CH={}
def material(kind):
    m=bpy.data.materials.new(kind); m.use_nodes=True; T=m.node_tree; N=T.nodes; K=T.links; p=next(n for n in N if n.type=='BSDF_PRINCIPLED')
    def n(t,**k):
        x=N.new(t); [setattr(x,a,b) for a,b in k.items()]; return x
    def put(v,s):
        if hasattr(v,'is_linked'): K.new(v,s)
        else: s.default_value=v
    def M(op,a,b=0.,clamp=True):
        x=n('ShaderNodeMath',operation=op,use_clamp=clamp); put(a,x.inputs[0]); put(b,x.inputs[1]); return x.outputs[0]
    def rg(v,a,b,c=0.,d=1.):
        x=n('ShaderNodeMapRange'); put(v,x.inputs[0]); [put(q,x.inputs[i+1]) for i,q in enumerate((a,b,c,d))]; return x.outputs[0]
    def mix(f,a,b,mode='MIX'):
        x=n('ShaderNodeMix',data_type='RGBA',blend_type=mode); put(f,x.inputs[0]); put(a,x.inputs[6]); put(b,x.inputs[7]); return x.outputs[2]
    g=n('ShaderNodeNewGeometry'); pos=g.outputs['Position']; nx,ny,nz_=n('ShaderNodeSeparateXYZ').outputs; K.new(g.outputs['Normal'],nx.node.inputs[0]); px,py,pz=n('ShaderNodeSeparateXYZ').outputs; K.new(pos,px.node.inputs[0])
    def noise(s,d=6,r=.6,sc=(1,1,1),rot=(0,0,0)):
        mp=n('ShaderNodeMapping'); mp.inputs['Scale'].default_value=sc; mp.inputs['Rotation'].default_value=rot; K.new(pos,mp.inputs[0])
        t=n('ShaderNodeTexNoise'); t.inputs['Scale'].default_value=s; t.inputs['Detail'].default_value=d; t.inputs['Roughness'].default_value=r; K.new(mp.outputs[0],t.inputs['Vector']); return t.outputs[0]
    isl=g.outputs['Random Per Island']; paint=kind=='paint'
    ao=n('ShaderNodeAmbientOcclusion',samples=8); ao.inputs['Distance'].default_value=.35; AO=ao.outputs['AO']
    bv=n('ShaderNodeBevel',samples=8); bv.inputs[0].default_value=.016
    wide=n('ShaderNodeBevel',samples=8); wide.inputs[0].default_value=.028; dt=n('ShaderNodeVectorMath',operation='DOT_PRODUCT'); K.new(wide.outputs[0],dt.inputs[0]); K.new(g.outputs['Normal'],dt.inputs[1])
    edge=M('MULTIPLY',rg(M('SUBTRACT',1.,dt.outputs['Value']),.01,.09),rg(AO,.35,.6))
    vert=rg(M('ABSOLUTE',nz_),.35,.7,1.,0.); up=rg(nz_,.4,.9); low=rg(pz,.25,1.55,1.,0.)
    metal=0.; rough=.7; team=0.; chip=0.
    if paint:
        e=lambda s,o,w:rg(noise(s,5,.5),o,o+w)
        c=mix(e(.62,.485,.012),(.030,.046,.018,1),(.115,.088,.044,1)); c=mix(e(.95,.585,.010),c,(.014,.015,.012,1))
        c=mix(1.,c,mix(isl,(.80,.80,.80,1),(1.22,1.18,1.12,1)),'MULTIPLY')
        c=mix(M('MULTIPLY',up,.12),c,(.15,.14,.10,1)); c=mix(rg(noise(4,9,.7),.45,.75,0.,.35),c,mix(.5,c,(.15,.15,.10,1)))
        # tactical number and team bands
        im=bpy.data.images.load(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'tank_number.png')); uv=n('ShaderNodeCombineXYZ'); sy=M('MULTIPLY',py,M('SIGN',px,0.,False),False)
        put(M('ADD',M('MULTIPLY',M('SUBTRACT',M('ABSOLUTE',py),.95,False),n0:=1.0,False),0.,False),uv.inputs[2])
        side=M('SIGN',px,0.,False); u=M('ADD',M('MULTIPLY',M('MULTIPLY',M('ADD',py,.95,False),side,False),1/.62,False),.5,False); v=M('DIVIDE',M('SUBTRACT',pz,1.66,False),.24,False)
        K.new(u,uv.inputs[0]); K.new(v,uv.inputs[1]); ti=n('ShaderNodeTexImage',image=im,extension='CLIP'); im.colorspace_settings.name='Non-Color'; K.new(uv.outputs[0],ti.inputs[0])
        where=M('MULTIPLY',M('GREATER_THAN',M('ABSOLUTE',px),1.2),M('MULTIPLY',M('GREATER_THAN',M('ABSOLUTE',nx),.8),M('GREATER_THAN',pz,1.62)))
        where=M('MULTIPLY',where,M('MULTIPLY',M('LESS_THAN',py,-.56),M('GREATER_THAN',py,-1.34)))
        num=M('MULTIPLY',M('MULTIPLY',ti.outputs[0],where),rg(noise(17,8,.7),.36,.46)); c=mix(num,c,(.52,.50,.43,1))
        def band(v,a,b): return M('MULTIPLY',M('GREATER_THAN',v,a),M('LESS_THAN',v,b))
        t1=band(py,4.45,4.68); top=M('MULTIPLY',M('GREATER_THAN',pz,1.6),M('MULTIPLY',band(py,-1.86,-1.36),band(M('ABSOLUTE',px),.70,.86)))
        rear=M('MULTIPLY',band(py,-3.95,-3.3),band(M('ABSOLUTE',px),.62,.76)); hs=M('MULTIPLY',M('GREATER_THAN',M('ABSOLUTE',px),1.25),M('MULTIPLY',M('GREATER_THAN',pz,1.40),band(py,-.68,-.50)))
        team=M('MULTIPLY',M('ADD',M('ADD',t1,top),M('ADD',rear,hs)),rg(noise(15,8,.7),.33,.42)); c=mix(team,c,(.45,.44,.41,1))
        # wear
        sc1=M('MULTIPLY',rg(noise(2.2,3,.5,(2,26,60),(.25,.1,.3)),.67,.70),rg(noise(1.7),.5,.6)); c=mix(M('MULTIPLY',sc1,.7),c,(.20,.19,.13,1))
        pr=M('MULTIPLY',edge,rg(noise(13,9,.72),.44,.52)); c=mix(pr,c,(.10,.042,.022,1)); chip=M('MULTIPLY',edge,rg(noise(13,9,.72),.51,.57)); spots=M('MULTIPLY',rg(noise(21,7,.7),.70,.73),.9); c=mix(spots,c,(.075,.035,.02,1))
        c=mix(chip,c,(.20,.19,.175,1)); metal=M('MULTIPLY',chip,.85)
        st=M('MULTIPLY',vert,rg(noise(1.,7,.6,(15,15,.9)),.55,.75)); c=mix(M('MULTIPLY',st,.55),c,(.030,.024,.017,1)); ru=M('MULTIPLY',vert,rg(noise(1.,6,.6,(11,11,.7),(0,0,.6)),.66,.78)); c=mix(M('MULTIPLY',ru,.6),c,(.12,.045,.016,1))
        rough=rg(noise(9,8),.3,.7,.50,.78); rough=M('SUBTRACT',rough,M('MULTIPLY',chip,.25))
    elif kind=='steel':
        ru=rg(noise(12,9,.7),.42,.62); c=mix(ru,(.055,.054,.052,1),(.095,.043,.020,1)); c=mix(edge,c,(.24,.235,.225,1)); metal=M('MULTIPLY',M('SUBTRACT',1.,M('MULTIPLY',ru,.8)),.85); rough=rg(ru,0.,1.,.42,.82)
    elif kind=='rubber': c=mix(edge,mix(noise(12),(.012,.012,.012,1),(.028,.027,.025,1)),(.05,.048,.045,1)); rough=.85
    elif kind=='wood': c=mix(noise(3,8,.7,(1,14,14)),(.05,.028,.015,1),(.20,.13,.07,1)); rough=.85
    elif kind=='cloth': c=mix(rg(noise(6),.35,.65),(.045,.046,.026,1),(.115,.10,.062,1)); c=mix(edge,c,(.16,.145,.10,1)); rough=.92
    else: c=(.012,.022,.035,1); rough=.07
    if kind!='glass':
        c=mix(rg(AO,.25,.85,.8,0.),c,(.022,.017,.012,1))
        dirt=M('MULTIPLY',M('ADD',M('MULTIPLY',low,.62),M('MULTIPLY',up,.10)),rg(noise(3.4,10,.68),.36,.60)); dirt=M('MAXIMUM',dirt,M('MULTIPLY',rg(AO,.35,.7,1.,0.),rg(noise(6,8),.4,.6,0.,.6)))
        c=mix(dirt,c,mix(noise(7),(.095,.068,.040,1),(.165,.125,.078,1)))
        vo=n('ShaderNodeTexVoronoi'); vo.inputs['Scale'].default_value=24; K.new(pos,vo.inputs['Vector'])
        sp=M('MULTIPLY',M('LESS_THAN',vo.outputs[0],rg(noise(5),.42,.7,0.,.42)),rg(pz,.5,1.6,1.,0.)); mudm=M('MAXIMUM',sp,M('MULTIPLY',rg(pz,.2,.95,1.,0.),rg(noise(2.6,9,.7),.50,.57))); c=mix(M('MULTIPLY',mudm,.9),c,(.042,.029,.018,1))
        for at,r in(((-2.02,-2.45,1.25),.85),((0,6.5,1.78),.6)):
            q=n('ShaderNodeVectorMath',operation='DISTANCE'); K.new(pos,q.inputs[0]); q.inputs[1].default_value=at; so=M('MULTIPLY',rg(q.outputs['Value'],r*.25,r,.92,0.),rg(noise(5,7),.25,.6,.55,1.)); c=mix(so,c,(.008,.008,.008,1))
        clean=M('SUBTRACT',1.,M('MAXIMUM',dirt,mudm)); metal=M('MULTIPLY',metal,clean); team=M('MULTIPLY',team,clean); rough=M('ADD',M('MULTIPLY',rough,clean),M('MULTIPLY',M('SUBTRACT',1.,clean),.92))
        h=M('ADD',M('ADD',M('MULTIPLY',noise(32,6,.6),.35,False),M('MULTIPLY',mudm,.8,False),False),M('ADD',M('MULTIPLY',chip,-.5,False),M('MULTIPLY',noise(4,8,.6),.5,False),False),False)
        bu=n('ShaderNodeBump'); bu.inputs['Strength'].default_value=.45; bu.inputs['Distance'].default_value=.010; K.new(h,bu.inputs['Height']); K.new(bv.outputs[0],bu.inputs['Normal']); K.new(bu.outputs[0],p.inputs['Normal'])
    ao2=n('ShaderNodeAmbientOcclusion',samples=8); ao2.inputs['Distance'].default_value=1.
    cb=n('ShaderNodeCombineColor'); put(metal,cb.inputs[0]); put(ao2.outputs['AO'],cb.inputs[1]); put(rough,cb.inputs[2])
    CH[m.name]=dict(color=c,mask=cb.outputs[0],team=team); m['pn']=p.name
    out=next(x for x in N if x.type=='OUTPUT_MATERIAL'); em=n('ShaderNodeEmission',name='EM'); im=n('ShaderNodeTexImage',name='BAKE'); N.active=im
    return m
OUT=sys.argv[-1]
P,ST,RB,WD,CL,GL=[material(k) for k in('paint','steel','rubber','wood','cloth','glass')]
# ---- hull, +Y is forward
def ring(w,y0,z0): return w,y0,z0
bm=bmesh.new(); prof=[(-3.25,1.42),(-3.35,.95),(-2.95,.48),(2.55,.48),(3.25,.88),(2.05,1.40)]
loft(bm,[[(x,y,z) for y,z in prof] for x in(-1.08,1.08)]); obj('hull',bm,P,.025)
bm=bmesh.new()
for s in(-1,1):
    box(bm,(s*1.42,-.2,1.33),(.70,6.1,.16)); box(bm,(s*1.42,3.0,1.25),(.70,.55,.05),E(-24)); box(bm,(s*1.42,-3.38,1.22),(.70,.42,.04),E(30))
    for y in(-2.4,-1.35,-.3,.75): box(bm,(s*1.50,y,1.50),(.48,.98,.22))
obj('fender',bm,P,.02)
bm=bmesh.new()   # side skirts in panels
for s in(-1,1):
    for i in range(6): box(bm,(s*(1.785+random.uniform(-.006,.012)),2.35-i*1.0,1.05),(.035,.97,.44),E(0,s*random.uniform(-1.5,3)))
obj('skirt',bm,RB,.008)
bm=bmesh.new()   # reactive armour on the glacis and hull sides
gl=E(-23.4)
for r in range(3):
    for i in range(7): box(bm,Vector((-.87+i*.29,2.35+r*.27,1.345-r*.117)),(.27,.27,.09),gl)
for s in(-1,1):
    for i in range(9): box(bm,(s*1.845,2.55-i*.30,1.17),(.09,.28,.30))
obj('era',bm,P,.012)
bm=bmesh.new()   # engine deck
for i in range(15): box(bm,(0,-2.0-i*.062,1.44),(1.7,.028,.06),E(25))
for x in(-.55,.55): box(bm,(x,-1.45,1.435),(.75,.62,.03))
for s in(-1,1):
    cyl(bm,(s*.95,2.72,1.36),(s*.95,2.86,1.36),.105); box(bm,(s*.95,2.76,1.36),(.30,.02,.28))
    cyl(bm,(s*.6,3.02,.72),(s*.6,3.3,.70),.05); cyl(bm,(s*.6,3.27,.62),(s*.6,3.27,.80),.075)
obj('deck',bm,ST,.006)
bm=bmesh.new()
for x in(-.52,.52): cyl(bm,(x-.45,-3.62,1.42),(x+.45,-3.62,1.42),.27,n=20); [cyl(bm,(x+k-.02,-3.62,1.42),(x+k+.02,-3.62,1.42),.283,n=20) for k in(-.3,0,.3)]
obj('drums',bm,P,.012)
bm=bmesh.new(); cyl(bm,(-1.2,-3.5,1.02),(1.2,-3.5,1.02),.12,n=14); obj('log',bm,WD,.02)
# ---- running gear
WY=[2.0-i*.80 for i in range(6)]; R=.375
rb,wh,hub=bmesh.new(),bmesh.new(),bmesh.new()
for s in(-1,1):
    for y in WY:
        for x in(1.30,1.55):
            cyl(rb,(s*(x-.085),y,.44),(s*(x+.085),y,.44),R,n=26); cyl(wh,(s*(x-.092),y,.44),(s*(x+.092),y,.44),R-.065,n=26)
        cyl(hub,(s*1.6,y,.44),(s*1.70,y,.44),.12,.09)
        for k in range(8):
            a=k*math.pi/4; cyl(hub,(s*1.63,y+.2*math.cos(a),.44+.2*math.sin(a)),(s*1.655,y+.2*math.cos(a),.44+.2*math.sin(a)),.028,n=8)
    for y,z,r in((2.88,.72,.27),(-2.92,.72,.31)):
        for x in(1.28,1.57):
            cyl(wh,(s*(x-.04),y,z),(s*(x+.04),y,z),r,n=22)
            for k in range(13):
                a=k*2*math.pi/13; box(hub,(s*x,y+(r+.01)*math.cos(a),z+(r+.01)*math.sin(a)),(.05,.06,.05),E(math.degrees(a)))
        cyl(hub,(s*1.2,y,z),(s*1.68,y,z),.10)
    for y in(1.6,0,-1.6): cyl(hub,(s*1.3,y,.98),(s*1.55,y,.98),.09)
obj('tyres',rb,RB,.02); obj('wheels',wh,P,.012); obj('hubs',hub,ST,.006)
def path():   # closed track line, equal steps
    pts=[]; add=lambda c,z,r,a0,a1:[pts.append((c+r*math.cos(math.radians(a0+(a1-a0)*i/14)),z+r*math.sin(math.radians(a0+(a1-a0)*i/14)))) for i in range(15)]
    add(2.88,.72,.33,95,-48); add(2.0,.44,.425,-48,-90); add(-2.0,.44,.425,-90,-132); add(-2.92,.72,.37,-132,-270)
    for i in range(1,24):
        t=i/24; y=-2.92+t*5.8; pts.append((y,1.085-.035*abs(math.sin(t*math.pi*4))))
    return pts
pts=path(); pts.append(pts[0]); L=[0]
for a,b in zip(pts,pts[1:]): L.append(L[-1]+math.dist(a,b))
n=round(L[-1]/.137); tr=bmesh.new(); pin=bmesh.new()
LINKS=[]
for k in range(n):
    d=L[-1]*k/n; i=max(j for j in range(len(L)-1) if L[j]<=d); t=(d-L[i])/max(1e-6,L[i+1]-L[i]); a,b=pts[i],pts[i+1]
    LINKS.append((a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t,math.atan2(b[1]-a[1],b[0]-a[0])))
tr.free(); pin.free()
# ---- turret
bm=bmesh.new()
def tr_ring(z,k,front):
    o=[]
    for i in range(40):
        a=2*math.pi*i/40; x=math.sin(a); y=math.cos(a); rx=1.22; ry=1.38 if y>0 else 1.30; e=.80
        o.append((rx*k*math.copysign(abs(x)**e,x),-.1+ry*k*math.copysign(abs(y)**e,y)*(front if y>0 else 1),z))
    return o
loft(bm,[tr_ring(1.44,.86,.95),tr_ring(1.60,.98,1),tr_ring(1.80,.98,.97),tr_ring(2.02,.86,.84),tr_ring(2.16,.66,.6),tr_ring(2.20,.4,.4)]); obj('turret',bm,P,.015)
bm=bmesh.new()   # wedge armour blocks on the front
for s in(-1,1):
    for i in range(5):
        a=math.radians(17+i*17); y=-.1+1.47*math.cos(a); x=s*1.36*math.sin(a)
        rz=-s*math.degrees(a)*.95
        box(bm,(x,y,1.86),(.36,.34,.11),E(0,0,rz)@E(-27)); box(bm,(x,y,1.63),(.36,.34,.11),E(0,0,rz)@E(27))
    for i in range(3): box(bm,(s*(.42+.0*i),.62-i*.32,2.17-.0*i),(.36,.29,.07),E(-9+i*7,s*7))
obj('era2',bm,P,.012)
bm=bmesh.new()
G=1.78
box(bm,(0,1.28,G),(.42,.5,.36)); cyl(bm,(0,1.45,G),(0,1.95,G),.155,.125,32)
cyl(bm,(0,1.9,G),(0,3.55,G),.098,n=20); cyl(bm,(0,3.5,G),(0,4.25,G),.135,n=20); cyl(bm,(0,4.2,G),(0,6.35,G),.085,.078,32); cyl(bm,(0,6.25,G),(0,6.42,G),.094,n=20)
for y in(2.2,2.75,3.3,4.7,5.3,5.85): cyl(bm,(0,y,G),(0,y+.05,G),.112 if y<4 else .096,n=20)
obj('gun',bm,P,.01)
bm=bmesh.new(); cyl(bm,(0,6.421,G),(0,6.425,G),.062,n=20); obj('bore',bm,RB)
bm=bmesh.new(); mg=bmesh.new(); gl2=bmesh.new()
cyl(bm,(.48,-.25,2.10),(.48,-.25,2.33),.40,.36,36); cyl(bm,(.48,-.25,2.33),(.48,-.25,2.37),.29,n=22); cyl(bm,(-.50,-.18,2.08),(-.50,-.18,2.25),.34,.31,36); cyl(bm,(-.5,-.18,2.25),(-.5,-.18,2.285),.27,n=22)
for k in range(5):
    a=math.radians(-60+k*30); box(bm,(.48+.35*math.sin(a),-.25+.35*math.cos(a),2.36),(.15,.09,.09),E(0,0,-math.degrees(a))); box(gl2,(.48+.40*math.sin(a),-.25+.40*math.cos(a),2.365),(.115,.012,.055),E(0,0,-math.degrees(a)))
box(bm,(-.55,.52,2.22),(.30,.42,.24)); box(gl2,(-.55,.735,2.23),(.22,.01,.15))
for s in(-1,1):
    for k in range(4):
        a=math.radians(100+k*9)*s; q=Vector((1.27*math.sin(a),-.1+1.33*math.cos(a),1.80)); d=Vector((math.sin(a*.8),math.cos(a*.8)+.5,.35)).normalized(); cyl(bm,q,q+d*.30,.05,n=16)
box(bm,(0,-1.62,1.78),(1.75,.45,.42)); box(bm,(1.18,-.95,1.78),(.28,.75,.36),E(0,0,14)); box(bm,(-1.18,-.95,1.78),(.28,.75,.36),E(0,0,-14))
obj('fit',bm,P,.012); obj('lens',gl2,GL)
box(mg,(.48,.18,2.56),(.10,.50,.13)); cyl(mg,(.48,.4,2.58),(.48,1.30,2.62),.022,n=12); cyl(mg,(.48,1.22,2.616),(.48,1.36,2.623),.034,n=12); box(mg,(.63,.15,2.54),(.17,.27,.2)); cyl(mg,(.48,.12,2.34),(.48,.12,2.52),.04)
cyl(mg,(-.85,-.95,2.0),(-.88,-1.05,4.1),.012,.005,8)
for z in(1.62,1.76,1.9):
    cyl(mg,(-.9,-1.95,z),(.9,-1.95,z),.012,n=8)
obj('mg',mg,ST,.004)
bm=bmesh.new()   # rolled tarpaulins and packs
for x,l,r,z in((-.45,.75,.14,2.10),(.42,.8,.12,2.09)): cyl(bm,(x-l/2,-1.6,z),(x+l/2,-1.6,z),r,n=20)
for x in(-.6,-.05,.5): box(bm,(x,-1.95,1.76),(.42,.2,.32),E(random.uniform(-6,6),0,random.uniform(-6,6)))
c=obj('packs',bm,CL,.05,seg=4)

bm=bmesh.new()
cyl(bm,(-1.76,-2.15,1.18),(-1.90,-2.15,1.18),.001); bm.clear(); box(bm,(-1.86,-2.2,1.2),(.16,.62,.2)); [box(bm,(-1.95,-2.44+k*.12,1.2),(.03,.03,.17)) for k in range(5)]
def rope(ps,r=.022):
    for p,q in zip(ps,ps[1:]): cyl(bm,p,q,r,n=6)
for s in(-1,1): rope([(s*(1.16+.03*math.sin(k*1.1)),1.0-k*.36,1.63+.012*math.sin(k*2.0)) for k in range(10)])
for x,y,z in((.48,-.25,2.40),(-.5,-.18,2.31)): rope([(x-.1,y-.14,z-.03),(x-.1,y-.14,z+.03),(x+.1,y-.14,z+.03),(x+.1,y-.14,z-.03)],.012)
for s in(-1,1):
    for y in(-2.4,-1.35,-.3,.75):
        for dy in(-.3,.3): box(bm,(s*1.745,y+dy,1.53),(.02,.05,.10))
rope([(-.75,-3.28,1.44),(-.75,-3.28,1.52),(.75,-3.28,1.52),(.75,-3.28,1.44)],.02)
obj('extra',bm,ST)
import time; T0=time.time()
bm=bmesh.new()   # one link, laid flat at the height of the ground run
for dx in(-.15,.15): box(bm,(1.425+dx,0,.30),(.275,.118,.045))
box(bm,(1.425,0,.332),(.56,.034,.035)); box(bm,(1.425,0,.22),(.05,.07,.12)); link=obj('link',bm,ST)
sc.render.engine='CYCLES'; pr=bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type='METAL'; pr.get_devices(); [setattr(d,'use',d.type=='METAL') for d in pr.devices]
sc.cycles.device='CPU'; sc.render.threads_mode='FIXED'; sc.render.threads=8; sc.cycles.samples=8
def only(o): bpy.ops.object.select_all(action='DESELECT'); [x.select_set(True) for x in o]; bpy.context.view_layer.objects.active=o[0]
body=[o for o in col.objects if o is not link]
for o in body:
    at=o.data.attributes.new('part','INT','FACE'); at.data.foreach_set('value',[int(o['part'])]*len(at.data))
only(body); bpy.ops.object.join(); body=bpy.context.object; body.name='body'
def unwrap(o,mg):
    only([o]); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(44),island_margin=mg,area_weight=0); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin=mg,rotate=True); bpy.ops.object.mode_set(mode='OBJECT')
unwrap(body,.0012); unwrap(link,.01); print('UV',round(time.time()-T0,1),flush=True)
def bake(o,tag,size):
    link.hide_render=o is not link; body.hide_render=o is not body
    for ch in('color','mask','team','normal'):
        im=bpy.data.images.new(f'{tag}_{ch}',size,size,alpha=False); im.colorspace_settings.name='sRGB' if ch=='color' else 'Non-Color'
        for s in o.material_slots:
            m=s.material; T=m.node_tree; em=T.nodes['EM']; T.nodes['BAKE'].image=im; T.nodes.active=T.nodes['BAKE']; ou=next(x for x in T.nodes if x.type=='OUTPUT_MATERIAL')
            if ch=='normal': T.links.new(T.nodes[m['pn']].outputs[0],ou.inputs[0]); continue
            v=CH[m.name][ch]; i=em.inputs[0]
            for l in list(i.links): T.links.remove(l)
            if hasattr(v,'is_linked'): T.links.new(v,i)
            else: i.default_value=v if isinstance(v,tuple) else (v,v,v,1)
            T.links.new(em.outputs[0],ou.inputs[0])
        only([o]); bpy.ops.object.bake(type='NORMAL' if ch=='normal' else 'EMIT',margin=6); im.filepath_raw=f'{OUT}/{tag}_{ch}.png'; im.file_format='PNG'; im.save()
        print('BAKED',tag,ch,round(time.time()-T0,1),flush=True)
bake(body,'body',2048); bake(link,'link',512)
# split into parts that move, build both tracks from the baked link
def split(k,name):
    bm=bmesh.new(); bm.from_mesh(body.data); la=bm.faces.layers.int['part']; bmesh.ops.delete(bm,geom=[f for f in bm.faces if f[la]!=k],context='FACES')
    me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new(name,me); col.objects.link(o); return o
parts=[split(k,n) for k,n in enumerate(('Hull','Turret','Gun'))]
bm=bmesh.new()
for s in(-1,1):
    for y,z,a in LINKS:
        k0=len(bm.verts); bm.from_mesh(link.data); bm.verts.ensure_lookup_table()
        x=Matrix.Translation((s*1.425,y,z))@Matrix.Rotation(a,4,'X')@Matrix.Translation((-1.425,0,-.30)); bmesh.ops.transform(bm,matrix=x,verts=bm.verts[k0:])
me=bpy.data.meshes.new('Track'); bm.to_mesh(me); bm.free(); tk=bpy.data.objects.new('Track',me); col.objects.link(tk); parts.append(tk)
def final(tag):
    m=bpy.data.materials.new('Tank_'+tag); m.use_nodes=True; T=m.node_tree; p=next(x for x in T.nodes if x.type=='BSDF_PRINCIPLED')
    def t(ch): x=T.nodes.new('ShaderNodeTexImage'); x.image=bpy.data.images[f'{tag}_{ch}']; return x.outputs[0]
    mx=T.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; T.links.new(t('team'),mx.inputs[0]); T.links.new(t('color'),mx.inputs[6]); mx.inputs[7].default_value=(.60,.20,.008,1); T.links.new(mx.outputs[2],p.inputs['Base Color'])
    sp=T.nodes.new('ShaderNodeSeparateColor'); T.links.new(t('mask'),sp.inputs[0]); T.links.new(sp.outputs[2],p.inputs['Roughness']); T.links.new(sp.outputs[0],p.inputs['Metallic']); q=T.nodes.new('ShaderNodeNormalMap'); T.links.new(t('normal'),q.inputs['Color']); T.links.new(q.outputs[0],p.inputs['Normal']); return m
FB,FL=final('body'),final('link'); tr=0
for o in parts:
    o.data.materials.clear(); o.data.materials.append(FL if o is tk else FB)
    for f in o.data.polygons: f.material_index=0
    o.data.calc_loop_triangles(); k=len(o.data.loop_triangles); tr+=k; print('PART',o.name,k)
print('TRIS',tr)
bpy.data.objects.remove(body); bpy.data.objects.remove(link)
only(parts); bpy.ops.export_scene.fbx(filepath=OUT+'/Tank.fbx',use_selection=True,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='OFF',use_tspace=True,bake_anim=False)
from mathutils import noise as nz
g=bmesh.new(); bmesh.ops.create_grid(g,x_segments=260,y_segments=260,size=60)
for v in g.verts: v.co.z=-.0+.10*nz.fractal(v.co*.35,1,2,5)-.05
gm=bpy.data.materials.new('g'); gm.use_nodes=True; T=gm.node_tree; p=next(x for x in T.nodes if x.type=='BSDF_PRINCIPLED'); p.inputs['Roughness'].default_value=.95
a=T.nodes.new('ShaderNodeTexNoise'); a.inputs['Scale'].default_value=130; a.inputs['Detail'].default_value=12; a.inputs['Roughness'].default_value=.7; r=T.nodes.new('ShaderNodeValToRGB'); e=r.color_ramp.elements; e[0].position=.36; e[1].position=.66; e[0].color=(.028,.030,.014,1); e[1].color=(.125,.10,.058,1); T.links.new(a.outputs[0],r.inputs[0]); T.links.new(r.outputs[0],p.inputs['Base Color']); b=T.nodes.new('ShaderNodeBump'); b.inputs['Distance'].default_value=.05; T.links.new(a.outputs[0],b.inputs['Height']); T.links.new(b.outputs[0],p.inputs['Normal']); obj('ground',g,gm)
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; W=w.node_tree; sk=W.nodes.new('ShaderNodeTexSky'); sk.sun_elevation=math.radians(32); sk.sun_rotation=math.radians(60)
bg=next(x for x in W.nodes if x.type=='BACKGROUND'); W.links.new(sk.outputs[0],bg.inputs[0]); bg.inputs[1].default_value=.15
bpy.ops.wm.save_as_mainfile(filepath=OUT+'/tank.blend'); print('EXPORTED',flush=True); sc.cycles.samples=20; sc.cycles.use_denoising=True; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=-.35
sc.render.resolution_x=1100; sc.render.resolution_y=660; cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); col.objects.link(co); sc.camera=co
for nme,loc,tgt,ln in(('r1',(6.4,7.4,2.7),(.1,.4,1.1),40),('r2',(-6.5,-6.8,4.2),(0,-.4,1.1),42),('r3',(7,-11,12),(0,.8,.8),50),('r4',(5.2,-1.6,2.6),(1.1,-.8,1.6),50)):
    co.location=loc; co.rotation_euler=(Vector(tgt)-Vector(loc)).to_track_quat('-Z','Y').to_euler(); cam.lens=ln; sc.render.filepath=f'{OUT}/{nme}.png'; bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=OUT+'/tank.blend'); print('ALL',round(time.time()-T0,1))
