-- Renga STDL 1.0; units mm, local origin as documented. No imported geometry.
local p=Style.GetParameterValues()
local model=ModelGeometry()
local eps=0.00001
local function check(ok,msg) if not ok then error(msg) end end
local function add(s) model:AddSolid(s) end
local function cyl(d,h,x,y,z)
  check(d>0 and h>0,'Cylinder dimensions must be positive')
  return CreateRightCircularCylinder(d/2,h):Shift(x or 0,y or 0,z or 0)
end
local function ring(od,id,t,x,y,z)
  check(od>id and id>0,'Outer diameter must exceed bore')
  return Subtract(cyl(od,t,x,y,z),cyl(id,t+2,x,y,(z or 0)-1))
end
local function holes(s,q,d,t,inside)
  for i,a in ipairs(q) do
    check(inside(a[1],a[2],d/2),'Hole outside plate or touching edge: '..i)
    for j=1,i-1 do local b=q[j]; check((a[1]-b[1])^2+(a[2]-b[2])^2>(d+eps)^2,'Holes overlap or touch') end
    s=Subtract(s,cyl(d,t+2,a[1],a[2],-1))
  end return s
end

local a,g=p.Dimensions,p.Holes; local o,b,t=a.Outer,a.Inner,a.Thickness
check(o>b,'Outer diameter must exceed bore')
local s=b>0 and ring(o,b,t,0,0,0) or cyl(o,t)
local q={}; for i=0,g.Count-1 do local v=math.rad(g.Angle)+2*math.pi*i/g.Count; q[#q+1]={g.PCD/2*math.cos(v),g.PCD/2*math.sin(v)} end
add(holes(s,q,g.Diameter,t,function(x,y,r) local u=math.sqrt(x*x+y*y); return u+r<o/2-eps and (b==0 or u-r>b/2+eps) end))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
