-- Renga STDL 1.0; units mm, local origin as documented. No imported geometry.
local p=Style.GetParameterValues()
local model=ModelGeometry()
local eps=0.00001
local function check(ok,msg) if not ok then error(msg) end end
local function add(s) model:AddSolid(s) end
local function poly(q,t,z)
  local a={} for i,v in ipairs(q) do a[i]=Point2D(v[1],v[2]) end
  return CreateRightPrism(a,t):Shift(0,0,z or 0)
end

local a=p.Dimensions; local b=a.Root; local w=a.Shape=='I' and b or a.Top
check(w>=b,'V weld top must exceed root')
add(poly({{-b/2,0},{b/2,0},{w/2,a.Depth},{-w/2,a.Depth}},a.Length))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
