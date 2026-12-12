# Diffractive Surfaces (Binary 2)

A **Binary 2** surface is a refracting surface that also carries a rotationally
symmetric diffractive phase, the surface relief of a kinoform. Hybrid
refractive/diffractive lenses use it: the diffractive power has the opposite
dispersion to glass, so a few percent of a lens's power placed in a diffractive
term corrects its axial colour without a second glass. Molded plastic hybrid
aspheres are the common example.

This chapter covers how the surface is defined, how LensHH-LT traces it, how to
design and optimize with it, and what is not supported yet.

## The surface

A Binary 2 surface has two parts:

1. **The sag** is an ordinary even asphere: the **Radius** and **Conic
   Constant** columns of the lens table and the `A2 … A16` polynomial on the
   **Aspheric** tab, exactly as for an Even Asphere surface (see *Getting
   Started ▸ Even Asphere surfaces*).
2. **The phase** is added on top of the sag and does not change its shape:

```
φ(r) = M · Σ Aᵢ · ρ²ⁱ ,    ρ = r / R ,    i = 1 … N   (N ≤ 8)
```

| Symbol | Name | Meaning |
|---|---|---|
| `φ` | Phase | In radians, at radial height `r` on the surface. It does not depend on wavelength. |
| `M` | Diffraction order | An integer, usually `1`. Never an optimization variable. |
| `R` | Normalization radius | In lens units (mm), `> 0`. It only scales the coefficients (see below). |
| `A1 … A8` | Phase coefficients | In radians. `A1` is the quadratic (power) term. |
| `N` | Number of terms | Only `A1 … AN` are used. |

### Editing the surface

Choose **Binary 2** in a row's **Surface Type** column, then open the row's
**Properties** (`…`) and the **Diffractive** tab. It has:

- **Diffraction order** `M` and **Normalization radius** `R`.
- **Number of terms** `N`, and a row for each coefficient `A1 … A8` with a
  **Variable** checkbox. Typing a non-zero value past `N` raises `N`. Rows past
  `N` are dimmed and can't be variables.
- **The focal length of the `A1` term alone** at the primary wavelength, updated as
  you type.

A surface converted from **Standard** or **Even Asphere** keeps its sag. A new
Binary 2 surface starts at order 1, `R = 1` and no terms, so the lens is
unchanged until you enter coefficients. A surface with a Zernike departure has
to have it cleared first, because the two use the same parameter slots.

### The normalization radius

`R` changes the numbers, not the lens: halving `R` and multiplying each `Aᵢ` by
`2²ⁱ` describes the same phase. `R = 1` gives coefficients in radians per mm²ⁱ,
which is how many catalog lenses are written. Setting `R` to about the surface's
semi-diameter gives coefficients that are all the size of the phase at the
edge, which makes them easier to compare and to bound. Pick one and keep it: `R`
is not an optimization variable.

## How it is traced

**Real rays.** A ray crossing the surface is refracted at the sag and also
bent by the grating equation. The tangential part of its direction changes by
the phase gradient:

```
n′ · s′ₜ = n · sₜ + (λ / 2π) · ∇φ
```

Its optical path gains `φ · λ / 2π`. Because the path change is a fixed number
of waves at every wavelength, the phase appears in OPD, wavefront, Zernike, PSF
and MTF exactly as a real kinoform's would. A ray that would leave in an
evanescent order (no real outgoing direction) fails, as at total internal
reflection, and is reported as vignetted.

**Paraxial.** The quadratic term gives the surface a paraxial power

```
K(λ) = − M · A1 · λ / (π · R²)        (λ in mm; K > 0 converges)
```

added to the refracting power of the sag. EFL, BFL, the pupils, the paraxial
ray data and the first-order report all include it at the wavelength each
quantity is evaluated at.

**Sign.** With `M = 1`, a **negative `A1`** is a **positive (converging)**
lens.

**Wavelength.** The diffractive power is proportional to `λ`, so it is
strongest in the red, which is the opposite of glass. Its Abbe number over
F, d and C is

```
V_diff = λd / (λF − λC) = 587.6 / (486.1 − 656.3) ≈ −3.45
```

It is small and negative, while a glass's is +20 to +90. This is the whole case
for the hybrid lens: a weak diffractive term cancels the colour of a strong
refracting one.

**Diffraction efficiency is not modelled.** All the light is assumed to go into
order `M`. A real kinoform puts a few percent into other orders, depending on
wavelength and on how the relief was made. The MTF and PSF are those of the
design order alone.

## Designing a hybrid achromat

For a thin refracting element of Abbe number `V` and a diffractive term on it,
axial colour vanishes when `K_r / V + K_d / V_diff = 0`. With total power
`K = K_r + K_d`:

```
K_d / K = V_diff / (V_diff − V)
```

For a plastic with `V ≈ 56` that is `3.45 / 59.5 ≈ 5.8 %` of the power in the
diffractive term. Glasses with a higher `V` need less.

A starting `A1` for a wanted diffractive focal length `f_d = 1 / K_d` follows
from the power formula:

```
A1 = − π · R² / (M · λ · f_d)
```

**Example.** A 50 mm lens in a `V ≈ 56` plastic needs about 5.8 % of its power
in the diffractive term, so `f_d ≈ 50 / 0.058 ≈ 860 mm`. With `R = 1`, `M = 1` and
`λ = 0.5876 µm = 5.876·10⁻⁴ mm`, the starting value is
`A1 = −π / (5.876·10⁻⁴ · 860) ≈ −6.2`. Then:

1. Make the surface Binary 2 and enter `N = 1` and the starting `A1`.
2. Mark `A1` as a variable, along with the curvatures. Add `A2` (and maybe
   `A3`) once the colour is close: these higher terms correct spherochromatism
   and the higher-order spherical aberration, as the sag's aspheric terms do.
3. Use a polychromatic image-quality operand (`SPOTM` or a WAVE family operand
   over all wavelengths) and an `EFL` target. For explicit colour targets,
   `EFL` takes a `Wave` input, so the F and C focal lengths can be held
   equal.
4. Optimize. The Diffractive tab's focal-length readout shows how much power
   the phase carries.

### A stock example: Edmund 21-222

The stock-lens catalog includes 16 Edmund plastic hybrid aspheres. They are in
`catalogs\Lenses\EdmundOptics\AsphericPlastic\PlasticHybridAspheric\` in the
installation folder and open like any `.lhlt`. The 21-222 (9 mm, 12 mm
diameter) has its phase on surface 2:

| | Value |
|---|---|
| `M`, `R` | 1, 1 mm |
| `A1`, `A2` | −29.345, −0.2434 |
| Diffractive focal length, `−π R² / (M·A1·λd)` | ≈ 182 mm |
| Lens EFL | ≈ 8.95 mm |

The phase carries about 5 % of the power, close to the thin-lens estimate for
its `V ≈ 56` plastic. Set `N = 0` on the Diffractive tab and the Chromatic
Focal Shift plot shows the colour the phase removes.

## Optimization

Each active `Aᵢ` can be a variable: the **Variable** checkbox on the Diffractive
tab, or the **Binary 2 phase** family in the bulk parameter dialogs. Bounds work
as for any variable.

| | What runs |
|---|---|
| Local optimization (LM) and the multistart / basin-hopping chains | The native engine, with **analytic derivatives** for the phase terms and for the curvature, thickness, conic and aspheric variables of every surface, including the Binary 2 surface's own sag. |
| A merit function with Seidel (`SPHS … LCS`, `SPHT … LCT`), Buchdahl or `PRMS` operands | Refused. These operands come from the aberration coefficients, which have no diffractive term, so evaluating the merit function stops with a message saying so. Use real-ray image-quality operands instead. |
| GPU pre-screens and GPU searches | Not used. The GPU does not trace the phase, so these runs leave a diffractive lens to the CPU. |

The **Preview** button of each optimizer dialog shows which of these a run
will use, and why (see *Optimization ▸ Preview*).

## Analyses

Every ray-traced analysis includes the phase: spot, ray and OPD fans,
wavefront, Zernike, MTF (FFT and geometric), PSF, field curvature and
distortion, longitudinal aberration, lateral colour, chromatic focal shift and
relative illumination. The first-order data include the diffractive power.

**Seidel and Buchdahl coefficients are not computed** for a lens with a
diffractive surface. The Seidel tab says so, and a merit function holding
Seidel, Buchdahl or `PRMS` operands stops with the same message. Rather than
report a sum over the refracting surfaces as if it described the lens, they
are refused. Ray fans, OPD fans and Zernike terms show the aberrations instead.

## Files and interfaces

- **`.lhlt`** saves the surface in full.
- **`.zmx`** reads and writes it as `TYPE BINARY_2`, with the order, normalization
  radius and coefficients.
- **Code V, OSLO, Optalix and Optiland** exports refuse a lens with a diffractive
  surface rather than write it without the phase.
- **CLI** `surface diffractive`, **MCP** `set_diffractive`, **API** `SetDiffractive`.
  See *API, CLI, and MCP*.

## Not supported yet

- Seidel and Buchdahl aberration coefficients, and their merit operands, as
  above.
- Diffraction efficiency and other diffraction orders.
- The GPU searches.
- Other diffractive surface types (non-rotationally-symmetric phases, gratings).
