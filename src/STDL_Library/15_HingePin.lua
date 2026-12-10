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
local function ry(s,a) return s:Rotate(CreateYAxis3D(),a) end

local a,c=p.Dimensions,p.Components; local d,l=a.Diameter,a.Length
check(a.Grip<=l,'Grip exceeds length')
local shaft=cyl(d,l)
if c.Head then check(a.HeadDiameter>d,'Head too small'); add(cyl(a.HeadDiameter,a.HeadThickness,0,0,-a.HeadThickness)) end
local z=a.Grip
if c.Washer then check(c.WasherID>=d and z+c.WasherT<=l,'Washer does not fit'); add(ring(c.WasherOD,c.WasherID,c.WasherT,0,0,z)); z=z+c.WasherT end
if c.Keeper then
  local k=c.KeeperDiameter; local u=l-c.EndOffset
  check(k<d and u-k/2>z and u+k/2<l and c.KeeperLength>d,'Keeper does not fit')
  shaft=Subtract(shaft,ry(cyl(k,d+2),math.pi/2):Shift(-d/2-1,0,u))
  add(ry(cyl(k,c.KeeperLength),math.pi/2):Shift(-c.KeeperLength/2,0,u))
end
add(shaft)

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
