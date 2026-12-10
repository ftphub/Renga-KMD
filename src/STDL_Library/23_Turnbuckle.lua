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
local function rx(s,a) return s:Rotate(CreateXAxis3D(),a) end

local a=p.Dimensions; local l=a.BodyLength; local e=a.Extension; local od,id,t=a.EyeOD,a.EyeID,a.EyeT
check(a.Rod<=a.BodyID and od>id and e>od/2 and t>=a.Rod/2,'Turnbuckle dimensions invalid')
add(ring(a.BodyOD,a.BodyID,l,0,0,-l/2))
for _,sgn in ipairs({-1,1}) do
  local z=sgn*(l/2+e); local b=sgn*(l/2+e-od/2)
  add(cyl(a.Rod,e-od/2,0,0,math.min(sgn*l/2,b)))
  add(rx(ring(od,id,t,0,0,0),-math.pi/2):Shift(0,-t/2,z))
end

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
