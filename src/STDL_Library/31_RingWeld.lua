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

local a=p.Dimensions; local r,k=a.Diameter/2,a.Leg
-- Exact annular 45-degree wedge: cone radius r+k, slope 1; truncate at z=k.
local cone=CreateRightCircularCone(r+k,r+k)
local truncated=Intersect(cone,cyl(2*(r+k+1),k))
add(Subtract(truncated,cyl(2*r,k+2,0,0,-1)))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
