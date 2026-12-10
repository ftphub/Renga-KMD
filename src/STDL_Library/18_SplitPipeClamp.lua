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
local function block(w,h,t,x,y,z)
  check(w>0 and h>0 and t>0,'Block dimensions must be positive')
  return CreateBlock(w,h,t):Shift(x or 0,y or 0,z or 0)
end
local function ring(od,id,t,x,y,z)
  check(od>id and id>0,'Outer diameter must exceed bore')
  return Subtract(cyl(od,t,x,y,z),cyl(id,t+2,x,y,(z or 0)-1))
end
local function rx(s,a) return s:Rotate(CreateXAxis3D(),a) end

local a=p.Dimensions; local r=a.Inner/2; local R=r+a.Wall; local w,g,e,d=a.Width,a.Gap,a.Ear,a.Hole
check(g/2<r and d<w and d<e,'Clamp gap or ear hole invalid')
local ringOD=2*R
for _,sign in ipairs({-1,1}) do
  local s=ring(ringOD,a.Inner,w,0,0,0)
  s=Subtract(s,block(4*R,2*R+g/2,w+2,0,-sign*(R-g/4),-1))
  -- Ears overlap the outer band near the split; bore is re-cut.
  for _,xsign in ipairs({-1,1}) do
    local ex=xsign*(R+e/2-a.Wall/2); local ey=sign*(g/2+a.Wall/2)
    s=Unite(s,block(e+a.Wall,a.Wall,w,ex,ey,0))
    s=Subtract(s,rx(cyl(d,a.Wall+2),-math.pi/2):Shift(xsign*(R+e/2),ey-a.Wall/2-1,w/2))
  end
  s=Subtract(s,cyl(a.Inner,w+2,0,0,-1)); add(s)
end

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
