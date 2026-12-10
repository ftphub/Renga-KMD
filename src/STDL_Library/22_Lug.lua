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

local a=p.Dimensions; local w,l,t,d=a.Width,a.Stem,a.Thickness,a.Hole
check(d<w and l>w/2,'Eye geometry invalid')
local s=Unite(block(w,l,t,0,l/2,0),cyl(w,t,0,l,0)); add(Subtract(s,cyl(d,t+2,0,l,-1)))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
