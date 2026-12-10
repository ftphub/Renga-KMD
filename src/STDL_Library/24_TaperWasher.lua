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
local function poly(q,t,z)
  local a={} for i,v in ipairs(q) do a[i]=Point2D(v[1],v[2]) end
  return CreateRightPrism(a,t):Shift(0,0,z or 0)
end
local function rx(s,a) return s:Rotate(CreateXAxis3D(),a) end

local a=p.Dimensions; local w,h,t,T,d=a.Width,a.Height,a.MinT,a.MaxT,a.Hole
check(T>=t and d<math.min(w,h),'Taper washer dimensions invalid')
-- Profile X/Z extruded along Y, transformed back to world.
local s=rx(poly({{-w/2,0},{w/2,0},{w/2,T},{-w/2,t}},h),math.pi/2):Shift(0,h/2,0)
add(Subtract(s,cyl(d,T+2,0,0,-1)))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
