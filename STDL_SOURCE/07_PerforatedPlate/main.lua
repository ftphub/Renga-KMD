-- Renga STDL; millimetres. Rectangular plate, 4 through holes, centred in XY.
local p = Style.GetParameterValues().Dimensions
local w, h, t, su, sv, d = p.Width, p.Depth, p.Thickness, p.StepU, p.StepV, p.HoleDiameter
assert(w > su + d and h > sv + d and su > d and sv > d and t > 0, "Invalid hole pattern")
local solid = CreateBlock(w, h, t)
for _, i in ipairs({-1, 1}) do
    for _, j in ipairs({-1, 1}) do
        local cutter = CreateRightCircularCylinder(d / 2, t + 2):Shift(i * su / 2, j * sv / 2, -1)
        solid = Subtract(solid, cutter)
    end
end
local model = ModelGeometry()
model:AddSolid(solid)
Style.SetDetailedGeometry(model)
Style.SetSymbolicGeometry(model)
