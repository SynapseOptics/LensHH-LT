# Polarization Ray Tracing

LensHH-LT traces the polarization state of a ray through the lens and reports
how much light gets through. At every surface the ray is refracted or reflected,
by a bare (Fresnel) interface or by a thin-film coating. Between surfaces the
glass absorbs some of it. The analyses answer questions such as:

- What is the transmission of the lens, per field and wavelength, for
  unpolarized light and for a given polarization?
- How much does each surface lose, and how much does an anti-reflection coating
  gain?
- How are the light's polarization state, its diattenuation and its retardance
  changed by the coatings and by fold mirrors?

Polarization is **analysis only**. It never changes the lens, and there are no
polarization operands in the merit function.

Everything is on the **Polarization** menu: **Polarization Analysis...** opens
the analysis window, and **Import Coating File...** converts coatings from a
Zemax coating file.

![The Polarization menu](images/Polarization/PolarizationMenu.png)

The screenshots in this chapter use the sample `CookeTriplet with Coatings.lhlt`:
the Cooke triplet with the shipped `BBAR-VIS` coating on the two outer elements
and `MGF2-QW` on the middle one. Open it from the samples to follow along.

## How it works

The trace runs in two passes:

1. **Geometry.** The ordinary real-ray trace, the same one every other analysis
   uses, with ray aiming, vignetting factors and coordinate breaks. For each
   surface it records the incoming and outgoing directions, the surface normal
   and the path length in the medium before the surface.
2. **Polarization.** A separate engine runs on that geometry:
   - It turns each surface into a 3 × 3 polarization ray-tracing matrix.
   - It multiplies the matrices together along the ray.
   - It applies the internal transmittance of each glass along the path.

   Bare surfaces use the Fresnel equations, and coated surfaces use the
   characteristic-matrix method for thin-film stacks. Both work for absorbing
   materials too, such as metals or an absorbing layer.

The polarization pass reads only the geometry, so it does not change the ray
path, the optimization or any other analysis.

## Coatings

A surface's coating is a **name**. Set it on the **Coating** tab of the
surface's **Properties** dialog. The tab has:

- a drop-down list of every coating LensHH-LT can find: **(none)** for a bare
  interface, `IDEAL`, `ABSORB`, then every `.tfd` in the folders below;
- **Refresh**, which reads the folders again after you add a `.tfd` while the
  dialog is open;
- **Open folder**, which opens your coating folder
  (`Documents\LensHH-LT\Coatings`), creating it if needed;
- **Import...**, which converts coatings from a Zemax coating file (see
  [Importing coatings from a Zemax coating file](#importing-coatings-from-a-zemax-coating-file));
- the **Reverse the layer order** option, usually left off (see
  [Which side is which](#which-side-is-which));
- a line saying where the name resolves, or why it does not;
- a line saying which layer faces which medium, with the option applied;
- a warning when **Reverse** puts the stack's substrate side towards the air,
  which is almost always a mistake.

![The Coating tab of surface 2 (glass to air) with BBAR-VIS](images/Polarization/CoatingTab.png)

The drop-down list shows the built-in names first, then the coatings in your
coating folder, then the shipped ones. Below, `AR_2L`, `AR_QHQ` and `AR_QW` were
imported from a coating file (see
[Importing coatings from a Zemax coating file](#importing-coatings-from-a-zemax-coating-file)).

![The coating drop-down list](images/Polarization/CoatingDropDown.png)

The **Coating** column of the Lens Data Editor, after **Properties**, shows
each surface's coating, with "(reversed)" when the layer order is reversed.
Hover over a name for the same details as the tab. The name is red when the
coating cannot be found, and amber when it is not used on that surface (the
object, the image, or a Coordinate Break, Paraxial or ABCD surface) or when
**Reverse** looks wrong.

![The Coating column of the Lens Data Editor](images/Polarization/LensEditorCoatingColumn.png)

### Coating files

A coating is a **ThinFilmDesigner design file**, `<name>.tfd`. ThinFilmDesigner
is the companion thin-film design program, and its JSON design file holds:

- the layers, from the incident medium to the substrate;
- each material's index model (Sellmeier, Cauchy, a tabulated n and k, or a
  catalog glass);
- the design's incident medium and substrate.

LensHH-LT looks for `<name>.tfd` in this order:

1. the folder of the lens file;
2. the user's coating folder, `Documents\LensHH-LT\Coatings`;
3. the coatings shipped with LensHH-LT (`catalogs\Coatings` in the install
   folder).

Name matching ignores case. A lens refers to its coatings by name only, so keep
a project's own coatings next to its lens file and they will travel with it.

### Importing coatings from a Zemax coating file

**Polarization → Import Coating File...** (also the **Import...** button on the
Coating tab) converts coatings from a Zemax coating file (`COATING.DAT` format)
into `.tfd` designs in your coating folder, `Documents\LensHH-LT\Coatings`.
Choose the file, tick the coatings to import, and press **Import**. Each one
becomes `<name>.tfd`, and from then on a surface can use it like any other
coating. The lens is not changed.

When you choose a file, the dialog lists every coating in it. A coating that
cannot be imported is greyed out, with the reason. In this example the first
two coatings are in waves at 550 nm, which the file gives in a comment above
each `COAT`; the third is in µm. `STACK_LOOP` uses a loop index, and `PASS90` is a
`TABLE` coating, so neither can be imported.

![The Import Coating File dialog after choosing a file](images/Polarization/ImportCoatingFile.png)

After **Import**, the log gives each coating's physical layer thicknesses and
notes on the conversion. Press **Open coating folder** to see the new `.tfd`
files.

![The Import Coating File dialog after importing](images/Polarization/ImportCoatingFileDone.png)

The file's `MATE` and `COAT` blocks are converted like this:

- **Materials.** Each `MATE` becomes a table of n and k against wavelength,
  interpolated linearly between rows and held at the ends. A material with one
  row has the same index at every wavelength. The file writes an absorber's
  imaginary part as negative; the `.tfd` stores k ≥ 0. A positive imaginary part
  below 10⁻³ is taken as rounding and read as 0, with a note. A larger one is
  refused.
- **Thicknesses.** A layer with `is_absolute` 1 is a physical thickness in µm.
  A layer with 0 (the default) is an optical thickness in waves. It is converted
  to a physical thickness t·λ₀/n(λ₀) at a reference wavelength λ₀:
  - the wavelength a comment directly above the `COAT` gives ("designed at
    550 nm"), when there is one and **Use the wavelength the file gives** is on;
  - otherwise the wavelength in the dialog, which defaults to the lens's primary
    wavelength.

  The thickness is then fixed, so the layer no longer follows a later change of
  the lens's wavelengths.
- **Substrate.** The file names none, so the `.tfd` gets glass of n = 1.52. On a
  lens surface the lens's own glass and air replace it, so it matters only on a
  mirror, behind the last layer.
- **Not imported:** `TABLE`, `IDEAL`, `IDEAL2` and `ENCRYPTED` coatings, which
  give their effect rather than their layers. Ideal coatings (`I.95` and so on)
  are not imported either; use `IDEAL` instead. A `COAT` with a loop index is
  refused: write its layers out in full. A taper is ignored, and the layers are
  taken at their nominal thickness. A `COAT` that names a material with no
  `MATE` in the file is refused.

The dialog lists every coating in the file, saying why any that cannot be
imported is refused. An existing `.tfd` of the same name is kept unless
**Replace an existing .tfd** is ticked. The imported files are ordinary
ThinFilmDesigner designs, so they open in ThinFilmDesigner too.

### Shipped coatings

| Name | What it is |
|---|---|
| `MGF2-QW` | A single quarter-wave layer of MgF₂ at 550 nm: the classic single-layer AR coating. |
| `BBAR-VIS` | A 4-layer SiO₂ / Nb₂O₅ broadband visible AR. At normal incidence on n = 1.52, R is at most 0.4 % from 480 to 680 nm, rising to 1.2 % at 420 nm. |
| `AL-BARE` | Bare aluminium, for mirrors. |
| `AL-MGF2` | Protected aluminium: Al with a quarter-wave MgF₂ overcoat at 550 nm, for mirrors. |
| `AG-BARE` | Bare silver, for mirrors. |
| `IDEAL` | Built in. Every ray passes, or on a mirror is reflected, with no loss and no phase change. |
| `ABSORB` | Built in. Every ray is stopped. |

The metal data are Palik's, from the ThinFilmDesigner material database.

### Which side is which

A surface's own media replace the design's incident medium and substrate. For a
lens surface, the coating's **substrate is the glass side**, whichever way the
light travels. So:

- a coating designed in air on glass is the right way round on both faces of a
  lens;
- light leaving the glass meets the last layer first;
- **Reverse the layer order** turns the stack round. Leave it off for an
  ordinary coating, on both faces: the glass-to-air face is already handled.
  Use it only for a `.tfd` that lists its layers from the glass outward, or for
  a coating deliberately deposited the other way round. Turned on for an AR
  coating on a glass-to-air face, it puts the stack upside down, and the face
  then transmits less than bare glass.

The Coating tab says which layer faces which medium, and warns when **Reverse**
turns the stack the wrong way round:

![The Coating tab warning when Reverse is on](images/Polarization/CoatingTabReverseWarning.png)

On a **mirror** the light always meets the first layer first. The design's
substrate (its exit medium, for example aluminium) is the reflector behind the
stack.

An uncoated mirror is a perfect reflector: it changes the polarization only as a
mirror's geometry does. Give it `AL-BARE` or `AG-BARE` for a real metal.

## Bulk absorption

Glass absorbs light along the path. The absorption comes from the glass catalog's
internal transmittance data: the `IT` lines of an AGF file, which give τ at
wavelength λ through thickness d. From these LensHH-LT computes an absorption
coefficient α = −ln(τ)/d:

- rows at the same wavelength are averaged;
- between wavelengths α is interpolated linearly;
- beyond the first or last wavelength the nearest value is held.

The transmittance along a path of length L is exp(−αL). Air, and glasses without
`IT` data, do not absorb.

## The Polarization window

**Polarization ▸ Polarization Analysis…** opens the window. It has three tabs:
Polarization Ray Trace, Transmission and Pupil Map. These settings at the top
apply to all of them:

- **Input polarization.** The choices are:
  - Unpolarized;
  - Linear X, Linear Y or Linear 45°;
  - Right or Left circular;
  - Custom: the amplitudes Ex and Ey and their phases, in degrees.
- **Coatings.** Clear this to treat every surface as bare, which shows what the
  coatings contribute.
- **Bulk absorption.** Clear this to ignore the glasses' internal transmittance.
- **Use vignetting factors**, as in the other analyses.

Every report can be copied or saved as text.

### Polarization Ray Trace

This tab traces one ray, chosen by field, wavelength and normalized pupil
coordinates Px, Py. The table has one row per surface:

| Column | Meaning |
|---|---|
| Type | Refract, Reflect, Ideal (a paraxial or ABCD surface: no Fresnel loss), Frame (a coordinate break) or Image. |
| Coating | The coating used, or `-` for a bare interface. |
| AOI | Angle of incidence, in degrees. |
| \|a_s\|, ph_s, \|a_p\|, ph_p | Amplitude and phase (degrees) of the s and p transmission or reflection coefficient. |
| Ts/Rs, Tp/Rp | The power transmittance, or reflectance on a mirror, for s and for p. |
| T int | Internal transmittance of the medium before the surface. |
| Total | Transmission of the input light up to and including this surface. |

Below the table the report gives:
- the transmission for the input state, for unpolarized light, and for X and Y
  linear light;
- the exit electric field and the exit direction;
- the exit polarization ellipse (orientation, ellipticity, axis ratio,
  handedness) and the degree of polarization;
- the Stokes vector;
- the 3 × 3 polarization ray-tracing matrix **P** of the whole path.

Here is the upper marginal ray (Px = 0, Py = 1) of the 20° field, unpolarized,
at 550 nm. Every surface is coated, so each one loses less than 1 %, apart from
surface 4: the ray meets its single-layer MgF₂ coating at 25°, and s light loses
2.7 % there. The ray reaches the image with 97.4 % of its power.

![The Polarization Ray Trace tab](images/Polarization/PolarizationRayTrace.png)

### Transmission

This tab gives, for every field and every wavelength, the transmission averaged
over the pupil. It has four columns: the input state, unpolarized light, X light
and Y light.

The pupil is sampled on a square grid clipped to the pupil circle:

- a grid of *N* has px, py = −1 + 2i/N for i = 0 … N, so a 32 grid is 33 × 33
  points, edges included;
- a ray that is vignetted or fails counts as 0;
- the sum is divided by every grid point inside the circle.

Vignetting therefore lowers the transmission. The **Rays** column shows how many
rays got through and how many were in the pupil. Each field's chief ray follows,
surface by surface.

For the coated Cooke triplet, every field transmits between 94.8 % and 98.4 %,
the most at 550 nm, where the coatings were designed. Off axis, X and Y light
differ by up to 3 %.

![The Transmission tab](images/Polarization/Transmission.png)

### Pupil Map

This tab shows how the polarization changes across the pupil, for one field and
one wavelength. Every point of the pupil grid (the same grid as the
Transmission tab) is traced, and its **Jones matrix** is worked out. **Show**
picks what is drawn:

| Show | What it draws |
|---|---|
| Polarization ellipse | The polarization ellipse of the exit light at each point. Black lines are linear light, red ellipses right-handed, blue left-handed; the size is the field amplitude. For unpolarized input it draws the polarized part of the exit light. Large grids are thinned to at most 17 ellipses across. |
| Transmission | The transmission of the input state at each point. |
| Diattenuation | (Tmax − Tmin) / (Tmax + Tmin), where Tmax and Tmin are the highest and lowest transmission over all input states. |
| Retardance | The phase difference, in degrees, that the ray picks up between its two eigen-polarizations. |
| Cross-polarization | The share of the exit power in the polarization orthogonal to the input. It needs a polarized input. |
| Jones pupil: amplitude | \|Jxx\|, \|Jxy\|, \|Jyx\|, \|Jyy\|. |
| Jones pupil: phase | The phase of each element, in degrees. |

Changing **Show** redraws the last map without tracing again. Vignetted points
are black. **Save image** writes PNG or SVG, and **Copy data** and **Save data**
give a summary followed by one row per pupil point.

The summary gives:
- the pupil-averaged transmission, the same figures as the Transmission tab;
- the mean, RMS and largest diattenuation and retardance;
- the largest ellipticity of the exit light;
- for a polarized input, the power-weighted mean and the largest
  cross-polarized share.

The Polarization Ray Trace report ends with the same Jones matrix and properties
for its one ray.

The three maps below are of the 20° field at 550 nm with Linear 45° input. With
these coatings the light stays almost linear and at 45° across the pupil:

![Pupil Map: polarization ellipse](images/Polarization/PupilMapEllipse.png)

Diattenuation is largest at the top and bottom of the pupil (±Py). The field is
in y, so those rays meet the surfaces at the largest angles:

![Pupil Map: diattenuation](images/Polarization/PupilMapDiattenuation.png)

Retardance is largest at the left and right edges (±Px), where the skew rays are
(see the note below). It is at most 1.4° here:

![Pupil Map: retardance](images/Polarization/PupilMapRetardance.png)

**Retardance in an uncoated lens.** Even bare glass gives some retardance away
from the meridional plane. The input and exit bases are tied to each ray's own
direction, and a skew ray turns its plane of incidence from surface to surface,
which shows up as a small rotation of the polarization: a circular retardance.
This is part of what a polarization-sensitive instrument sees. On axis, a bare
lens has no retardance at all.

## Conventions

- **Amplitudes are flux-normalized.** |a_s|² and |a_p|² are the power that
  passes, or is reflected, for that polarization, so the Total column adds up
  energy directly. For a bare interface these are the Fresnel coefficients times
  √(n₂ cos θ_t / n₁ cos θ_i).
- **Phase.** Fields go as exp(−iωt), and complex indices are written n + ik with
  k ≥ 0 for an absorbing material. ThinFilmDesigner computes in the opposite
  (thin-film) convention, so its phases have the opposite sign; the reflectance
  and transmittance are the same in both.
- **s and p.** s is perpendicular to the plane of incidence, along k_in × k_out.
  When the ray does not bend (normal incidence on a flat or a
  dummy surface) s is taken from the surface normal, and for a ray along the normal
  from the same x/y rule as the input basis.
- **Input basis.** The x and y directions of the input light are fixed for each
  ray: y′ is along k × x̂ and x′ is y′ × k. They are the global x and y for a ray
  along the axis and stay smooth across the pupil. Unpolarized light is the
  average of x′ and y′.
- **Handedness.** "Right" means S₃ > 0.
- **Jones matrix.** J maps the input field, in the input basis of the ray (x′,
  y′), to the exit field, in the same rule's basis for the exit direction (x″,
  y″). It uses the flux-normalized amplitudes, so |J e|² is the power that
  passes for the input e. Its phases come from the interfaces only: the optical
  path, which the Wavefront Map shows, is left out.
- **Diattenuation and retardance** come from the polar decomposition J = U·H.
  H = √(J†J) holds the diattenuation, and its axis is the input state that is
  transmitted best. U holds the retardance, from 0 to 180°, and its axis is the
  fast eigen-polarization. An axis's ellipticity is 0 for a linear retarder or
  diattenuator and ±45° for a circular one. When J is singular, as for a
  polarizer, retardance is undefined.
- **Cross-polarization** compares the exit field with the input state, taking
  x″ and y″ as the continuation of x′ and y′.

## From the CLI, MCP and API

The CLI has the `polarization` command:

```
polarization coat 2 BBAR-VIS            set a surface's coating (none removes it; add reverse)
polarization coatings                   coatings found, folders searched, coated surfaces
polarization import COATING.DAT list    the coatings in a Zemax coating file
polarization import COATING.DAT coat=AR,BBAR ref=550   convert them to .tfd (overwrite replaces)
polarization ray field=3 py=1 input=x   one ray, surface by surface
polarization transmission grid=32 input=rcp out=transmission.txt
polarization map field=3 input=x show=retardance svg=retardance.svg out=map.txt
```

`polarization map` takes `field=`, `wave=`, `grid=` and `input=`. It prints the summary and the
point table. `svg=` draws one map; `show=` picks it: `ellipse` (the default), `transmission`,
`diattenuation`, `retardance`, `cross`, `jones-amplitude` or `jones-phase`.

`input=` takes `unpolarized`, `x`, `y`, `45`, `rcp`, `lcp`, or `Ex,Ey[,phaseX,phaseY]`.
The options are `nocoat`, `noabsorb`, `vignetting` and `out=<file>`.

The MCP tools are:

- `set_coating` and `list_coatings`. Both say which layer faces which medium, and warn
  when `reversed` puts the stack's substrate side towards the air, as the Coating tab
  does.
- `polarization_ray_trace`, `polarization_transmission` and `polarization_pupil_map`,
  which return the reports as text. The pupil-map tool returns the summary; `savePath`
  writes the point table and `svgPath` one map.
- `render_polarization_pupil_map`, `render_polarization_transmission` and
  `render_polarization_ray_trace`, which show the same results in the render window:
  the pupil map in any of its views (`show`), and the two reports as text pages.
  `savePngPath` also saves the picture, and `refresh_render` redraws it after the lens
  changes.
- `list_coating_file` and `import_coating_file`, which list a Zemax coating file and
  convert its coatings to `.tfd` files in the user coating folder, as the GUI's
  Import Coating File does (`coatings`, `referenceWavelengthNm`, `useFileReference`,
  `overwrite`).
- `polarization_settings`, which shows, changes or resets the settings the session
  remembers. Like the GUI's Polarization window, every polarization tool keeps the
  settings it is given (`input`, `coatings`, `bulkAbsorption`, `useVignettingFactors`,
  the transmission and pupil-map `gridSize`, and the pupil-map `show`) and uses them in
  later calls that leave them out. Each reply starts with the settings it used. They
  last for the session, across lens loads; `reset=true` restores the defaults
  (unpolarized; coatings and bulk absorption on; vignetting factors off; grids 32;
  show ellipse).

The API methods on `LensHHSession` are:
- `SetCoating`;
- `AvailableCoatings`;
- `PolarizationRayTrace`, `PolarizationTransmission` and `PolarizationPupilMap`,
  which return the results as objects;
- `ExportPolarizationRayText`, `ExportPolarizationTransmissionText` and
  `ExportPolarizationPupilMapText`;
- `RenderPolarizationPupilMap`, which returns the SVG of one map.

Coatings are saved in `.lhlt` files. They are read from and written to `.zmx`
files as `COAT <name>`; the name is kept. To use the coating itself, import it
from the coating file (see [Importing coatings from a Zemax coating file](#importing-coatings-from-a-zemax-coating-file)).

## Accuracy

- The thin-film engine agrees with ThinFilmDesigner to 1e-13 in R and T, and to
  1e-9° in phase.
- The polarization ray-tracing matrix agrees with the open-source Optiland
  polarized ray tracer to rounding, about 1e-15. This was checked on an
  air-spaced doublet, on and off axis.
- The Jones pupil agrees with Optiland's Jones pupil analysis to about 2e-15, on
  a 9 × 9 grid on and off axis.
- Diattenuation and retardance are checked against known retarders,
  diattenuators and their combinations.
## Limits

- Analysis only: there are no polarization merit operands.
- Glasses are isotropic. Birefringent crystals and stress birefringence are not
  modelled.
- Each surface is one interaction. Light reflected back inside the lens (ghosts)
  is not traced.
- A coating does not change the ray path, because its thickness is not part of
  the geometry.
