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

local a=p.Dimensions; local w,h,t,r,d=a.Width,a.Height,a.Thickness,a.Radius,a.Depth
check(d<math.min(h,2*r) and math.abs(a.Offset)+r<w/2,'Notch too large')
add(Subtract(block(w,h,t),cyl(2*r,t+2,a.Offset,h/2+r-d,-1)))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
