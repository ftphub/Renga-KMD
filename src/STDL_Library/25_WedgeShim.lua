-- Renga STDL 1.0; units mm, local origin as documented. No imported geometry.
local p=Style.GetParameterValues()
local model=ModelGeometry()
local eps=0.00001
local function add(s) model:AddSolid(s) end
local function poly(q,t,z)
  local a={} for i,v in ipairs(q) do a[i]=Point2D(v[1],v[2]) end
  return CreateRightPrism(a,t):Shift(0,0,z or 0)
end
local function rx(s,a) return s:Rotate(CreateXAxis3D(),a) end

local a=p.Dimensions; local w,h,t,T=a.Width,a.Height,a.MinT,a.MaxT
add(rx(poly({{-w/2,0},{w/2,0},{w/2,T},{-w/2,t}},h),math.pi/2):Shift(0,h/2,0))

Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
