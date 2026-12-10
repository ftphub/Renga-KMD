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

local a=p.Dimensions; local k,l=a.Leg,a.Segment
check(a.Count==1 or a.Pitch>l,'Weld segments must be separated')
for i=0,a.Count-1 do add(poly({{0,0},{k,0},{0,k}},l,a.Offset+i*a.Pitch)) end

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
