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

local a,c=p.Dimensions,p.Weld; local d=a.Diameter
check(a.HeadOD>d,'Head must exceed rod'); add(cyl(d,a.Length)); add(cyl(a.HeadOD,a.HeadT,0,0,a.Length))
if c.Enabled then check(c.Outer>d and c.Height<a.Length,'Weld collar invalid'); add(ring(c.Outer,d,c.Height,0,0,0)) end

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
