-- Renga STDL 1.0; mm; generated from common source; no STEP.
local p=Style.GetParameterValues()
local a=p.Dimensions
local model=ModelGeometry()
local pi=math.pi
local function check(v,s) if not v then error(s) end end
local function add(s) model:AddSolid(s) end
local function c(d,h,x,y,z) check(d>0 and h>0,'Invalid cylinder'); return CreateRightCircularCylinder(d/2,h):Shift(x or 0,y or 0,z or 0) end
local function b(w,h,t,x,y,z) check(w>0 and h>0 and t>0,'Invalid block'); return CreateBlock(w,h,t):Shift(x or 0,y or 0,z or 0) end
local function poly(q,h,z) check(#q>=3 and h>0,'Invalid prism'); local t={} for i,v in ipairs(q) do t[i]=Point2D(v[1],v[2]) end return CreateRightPrism(t,h):Shift(0,0,z or 0) end
local function rx(s,v) return s:Rotate(CreateXAxis3D(),v) end
local function ry(s,v) return s:Rotate(CreateYAxis3D(),v) end
local function rz(s,v) return s:Rotate(CreateZAxis3D(),v) end
local function hex(w,h,z) local q={} for i=0,5 do local t=i*pi/3; q[#q+1]={w/math.sqrt(3)*math.cos(t),w/math.sqrt(3)*math.sin(t)} end return poly(q,h,z) end
local function ring(od,id,h,x,y,z) check(od>id and id>0,'Invalid bore'); return Subtract(c(od,h,x,y,z),c(id,h+2,x,y,(z or 0)-1)) end
local function nut(d,w,h,z) check(w>d,'Nut too narrow'); return Subtract(hex(w,h,z),c(d,h+2,0,0,z-1)) end
local function frustum(d1,d2,h,z) check(d1>d2 and d2>0,'Invalid taper'); local H=h*d1/(d1-d2); return Intersect(CreateRightCircularCone(d1/2,H):Shift(0,0,z),c(d1+2,h,0,0,z)) end
local function rod(d,P,Q) local dx,dy,dz=Q[1]-P[1],Q[2]-P[2],Q[3]-P[3]; local l=math.sqrt(dx*dx+dy*dy+dz*dz); check(l>0,'Zero rod length'); local s=c(d,l); s=ry(s,math.acos(math.max(-1,math.min(1,dz/l)))); s=rz(s,math.atan(dy,dx)); return s:Shift(table.unpack(P)) end
local function line(P,Q) return CreateLineSegment3D(Point3D(table.unpack(P)),Point3D(table.unpack(Q))) end
local function arc(P,Q,S) return CreateArc3DByThreePoints(Point3D(table.unpack(P)),Point3D(table.unpack(Q)),Point3D(table.unpack(S))) end
local function sweep(d,q) return CreateSweptDiskSolid(d/2,0,CreateCompositeCurve3D(q)) end
local function sector(ro,ri,start,angle,h,z) check(ro>ri and ri>0 and angle>0 and angle<360,'Invalid sector'); local q={}; local n=math.max(3,math.ceil(angle/5)); for i=0,n do local t=(start+angle*i/n)*pi/180; q[#q+1]={ro*math.cos(t),ro*math.sin(t)} end for i=n,0,-1 do local t=(start+angle*i/n)*pi/180; q[#q+1]={ri*math.cos(t),ri*math.sin(t)} end return poly(q,h,z) end
local function holegrid(s,w,h,t,g,z) local q={} z=z or 0; for i=1,g.NX do for j=1,g.NY do local x=(i-(g.NX+1)/2)*g.StepX+g.OffsetX; local y=(j-(g.NY+1)/2)*g.StepY+g.OffsetY; local r=g.Hole/2; check(math.abs(x)+r<w/2 and math.abs(y)+r<h/2,'Hole outside plate'); for _,v in ipairs(q) do check((v[1]-x)^2+(v[2]-y)^2>g.Hole^2,'Overlapping holes') end; q[#q+1]={x,y}; s=Subtract(s,c(g.Hole,t+2,x,y,z-1)) end end return s end
local function coords(text,n) local q={} if text=='—' then return q end; for token in string.gmatch(text,'[^;]+') do local v={} for x in string.gmatch(token,'[^,]+') do local k=tonumber(x); check(k and k==k and math.abs(k)<1e6,'Invalid coordinate'); v[#v+1]=k end check(#v==n,'Wrong coordinate count'); q[#q+1]=v; check(#q<=128,'Too many points') end return q end
local function cross(A,B,C) return (B[1]-A[1])*(C[2]-A[2])-(B[2]-A[2])*(C[1]-A[1]) end
local function dist(P,A,B) local x,y=B[1]-A[1],B[2]-A[2]; local n=x*x+y*y; check(n>1e-10,'Duplicate vertices'); local t=math.max(0,math.min(1,((P[1]-A[1])*x+(P[2]-A[2])*y)/n)); return math.sqrt((P[1]-A[1]-t*x)^2+(P[2]-A[2]-t*y)^2) end
local function edgesTouch(A,B,C,D) return (cross(A,B,C)*cross(A,B,D)<0 and cross(C,D,A)*cross(C,D,B)<0) or math.min(dist(A,C,D),dist(B,C,D),dist(C,A,B),dist(D,A,B))<1e-6 end
local function contour(q) check(#q>=3,'At least 3 vertices'); local area=0; for i,A in ipairs(q) do local B=q[i%#q+1]; check(dist(A,A,B)==0,'Invalid edge'); area=area+A[1]*B[2]-A[2]*B[1]; for j=i+1,#q do if j~=i+1 and not(i==1 and j==#q) then check(not edgesTouch(A,B,q[j],q[j%#q+1]),'Self-intersecting contour') end end end check(math.abs(area)>1e-6,'Zero polygon area'); if area<0 then local t={} for i=#q,1,-1 do t[#t+1]=q[i] end return t end return q end
local function inside(P,q,r) local hit=false; for i,A in ipairs(q) do local B=q[i%#q+1]; if dist(P,A,B)<=r+1e-6 then return false end; if (A[2]>P[2])~=(B[2]>P[2]) and P[1]<(B[1]-A[1])*(P[2]-A[2])/(B[2]-A[2])+A[1] then hit=not hit end end return hit end
local function drill(s,q,h,text) local done={} for _,v in ipairs(coords(text,3)) do local r=v[3]/2; check(r>0 and inside(v,q,r),'Hole outside contour'); for _,u in ipairs(done) do check((v[1]-u[1])^2+(v[2]-u[2])^2>(r+u[3]/2)^2,'Holes overlap') end; done[#done+1]=v; s=Subtract(s,c(v[3],h+2,v[1],v[2],-1)) end return s end
local function weld(k1,k2,l,x,y,z) return poly({{0,0},{k1,0},{0,k2}},l):Shift(x or 0,y or 0,z or 0) end
local function capslot(l,d,t,x,y,z) check(l>=d,'Slot length too short'); if l==d then return c(d,t,x,y,z) end; local k=(l-d)/2; return Unite(Unite(b(l-d,d,t,x,y,z),c(d,t,x-k,y,z)),c(d,t,x+k,y,z)) end

local function bent(points,t,r,length)
 check(t>0 and r>0 and #points>=2,'Invalid bent plate'); local rc=r+t/2; local center={points[1]}; local prev=points[1]
 for i=2,#points-1 do local A,B,C=points[i-1],points[i],points[i+1]; local ax,ay=B[1]-A[1],B[2]-A[2]; local bx,by=C[1]-B[1],C[2]-B[2]; local la,lb=math.sqrt(ax*ax+ay*ay),math.sqrt(bx*bx+by*by); check(la>0 and lb>0,'Zero leg'); ax,ay,bx,by=ax/la,ay/la,bx/lb,by/lb; local delta=math.atan(ax*by-ay*bx,ax*bx+ay*by); check(math.abs(delta)>1e-5 and math.abs(delta)<pi-1e-4,'Invalid bend angle'); local trim=rc*math.tan(math.abs(delta)/2); local U={B[1]-ax*trim,B[2]-ay*trim}; local V={B[1]+bx*trim,B[2]+by*trim}; check(trim<la and trim<lb and (U[1]-prev[1])*ax+(U[2]-prev[2])*ay>1e-5,'Leg too short for radius'); local sign=delta>0 and 1 or -1; local cx,cy=U[1]-ay*sign*rc,U[2]+ax*sign*rc; local start=math.atan(U[2]-cy,U[1]-cx); local count=math.max(2,math.ceil(math.abs(delta)*180/pi/5)); for j=0,count do local ang=start+delta*j/count; center[#center+1]={cx+rc*math.cos(ang),cy+rc*math.sin(ang)} end; prev=V end
 local last=points[#points]; check((last[1]-prev[1])*(last[1]-points[#points-1][1])+(last[2]-prev[2])*(last[2]-points[#points-1][2])>1e-5,'Last leg too short'); center[#center+1]=last
 local left,right={},{}; for i,P in ipairs(center) do local A=center[math.max(1,i-1)]; local B=center[math.min(#center,i+1)]; local dx,dy=B[1]-A[1],B[2]-A[2]; local len=math.sqrt(dx*dx+dy*dy); check(len>0,'Zero path'); left[i]={P[1]-dy/len*t/2,P[2]+dx/len*t/2}; right[i]={P[1]+dy/len*t/2,P[2]-dx/len*t/2} end; for i=#right,1,-1 do left[#left+1]=right[i] end; return poly(contour(left),length)
end
add(bent({{0,a.L1},{0,0},{a.L2,0},{a.L2,-a.L3}},a.Thickness,a.Radius,a.Length))
Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
