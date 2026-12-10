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
local function rx(s,a) return s:Rotate(CreateXAxis3D(),a) end

local a,c=p.Dimensions,p.Shank; local w,h,t,g,b,d=a.Width,a.Height,a.Thickness,a.Gap,a.Base,a.Hole
local z=h-a.EndOffset
check(d<w and z-d/2>b and z+d/2<h,'Clevis hole invalid')
local s=block(w,g+2*t,b)
for _,sign in ipairs({-1,1}) do s=Unite(s,block(w,t,h-b,0,sign*(g+t)/2,b)) end
s=Subtract(s,rx(cyl(d,g+2*t+2),-math.pi/2):Shift(0,-(g+2*t)/2-1,z)); add(s)
if c.Enabled then check(c.Diameter<=math.min(w,g+2*t),'Shank too large'); add(cyl(c.Diameter,c.Length,0,0,-c.Length)) end

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
