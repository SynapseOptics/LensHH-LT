# Changelog

All notable changes to LensHH-LT and the LensHH-LT-Engine.

## 1.0.168 — 2026-12-31

### Fixed

- **Faster optimization with dense wavefront merits.** A WAVEX or WAVEXR operand with a large
  GridSize over many fields and wavelengths made every optimization step very slow: the time grew with
  the square of the ray count, so GridSize 64 over 6 fields and 7 wavelengths took minutes per step and
  the optimizer looked stalled. It now grows in proportion to the ray count (that case: 1.4 s per step),
  with unchanged results.

## 1.0.167 — 2026-12-31

### Fixed

- **Wavefront error in folded systems.** After an odd number of mirrors, the OPD fan, the wavefront
  map, the FFT MTF and PSF, and the WAVEX/WAVEXR merit operands put the reference sphere on the wrong
  side of the image. The error grows with defocus, so it was small near best focus. A lens folded by a
  flat mirror now gives the same wavefront as the same lens unfolded.

## 1.0.166 — 2026-12-23

### New

- **Polarization ray tracing.** A new **Polarization** menu opens a window with three analyses:
  - **Polarization Ray Trace** follows one ray surface by surface. For each surface it gives the
    angle of incidence, the s and p amplitudes and phases, the Fresnel or coating T and R, the
    glass's internal transmittance and the running transmission. It then gives the exit field,
    its polarization ellipse, the Stokes vector and the 3 × 3 polarization ray-tracing matrix.
  - **Transmission** gives the pupil-averaged transmission of every field and wavelength, for
    the chosen input and for unpolarized, X and Y light.
  - **Pupil Map** shows, for one field and wavelength, how the polarization varies across the
    pupil: the exit polarization ellipses, the transmission, diattenuation, retardance and
    cross-polarization, and the Jones pupil (amplitude and phase of each element). Maps save as
    PNG or SVG, and the data as text. The ray trace report also gives its ray's Jones matrix,
    diattenuation and retardance.

  The input can be unpolarized, linear, circular, or any Ex/Ey with phases. Coatings and bulk
  absorption can each be switched off, to show what they contribute. The analysis never changes
  the lens, and it adds no merit operands.
  - **Coatings** are named per surface on a new **Coating** tab of the surface Properties dialog.
    - The tab lists every coating found in a drop-down, with **Refresh** and **Open folder**
      buttons.
    - The tab says which layer faces which medium. It warns when **Reverse the layer order**
      puts the stack's substrate side towards the air: a glass-to-air face is already handled,
      so an ordinary coating needs Reverse off on both faces of a lens.
    - A new **Coating** column in the Lens Data Editor, after **Properties**, shows each surface's
      coating, with the details on hover. The name is red when the coating cannot be found, and
      amber when it is not used on that surface or Reverse looks wrong.
    - A name is a ThinFilmDesigner design, `<name>.tfd`, looked for in this order: the lens
      file's folder, `Documents\LensHH-LT\Coatings`, then the shipped coatings.
    - The shipped coatings are `MGF2-QW`, `BBAR-VIS`, `AL-BARE`, `AL-MGF2` and `AG-BARE`; `IDEAL`
      and `ABSORB` are built in.
    - The stack's substrate is the glass side, and the layer order can be reversed.
    - On a mirror, the design's substrate is the reflector.
    - Coatings are saved in `.lhlt` files and read from and written to `.zmx` files (`COAT`).
    - **Polarization → Import Coating File...** (also **Import...** on the Coating tab) converts
      the layer-stack coatings of a Zemax coating file (`COATING.DAT` format) to `.tfd` designs in
      the user coating folder. Materials become n, k tables; layers in waves become physical
      thicknesses at the wavelength the file gives, or at the lens's primary wavelength. The dialog
      lists every coating in the file and says why any cannot be imported (`TABLE`, `IDEAL`,
      encrypted, loops, missing materials). CLI `polarization import`; MCP `list_coating_file` and
      `import_coating_file`.
  - **Glass absorption** comes from the catalogs' internal transmittance data (AGF `IT` lines).
  - CLI `polarization` (`coat`, `coatings`, `ray`, `transmission`, `map`). MCP `set_coating`,
    `list_coatings`, `polarization_ray_trace`, `polarization_transmission`,
    `polarization_pupil_map`. API `SetCoating`, `PolarizationRayTrace`, `PolarizationTransmission`,
    `PolarizationPupilMap`, `RenderPolarizationPupilMap` and the text exports.
  - The MCP render window shows the polarization results: `render_polarization_pupil_map`
    (every view of the pupil map), `render_polarization_transmission` and
    `render_polarization_ray_trace` (the reports as text pages). Each can also save a PNG, and
    `refresh_render` redraws them. `set_coating` and `list_coatings` say which layer faces which
    medium, and warn when `reversed` puts the stack's substrate side towards the air.
  - The MCP remembers the polarization settings (input, coatings, bulk absorption, vignetting
    factors, grid sizes, pupil-map view) for the session, as the GUI window does: a setting given to
    any polarization tool is used by later calls until changed. `polarization_settings` shows,
    changes and resets them, and each reply starts with the settings it used.
  - A new User Guide chapter, **Polarization Ray Tracing**, with screenshots, and a new sample,
    `CookeTriplet with Coatings.lhlt`, which the chapter uses.

### Fixed

- **User Guide links on the website and in the PDF.**
  - The website help now has every chapter of the PDF. The **Automatic Vignetting Factors**,
    **Semi-Diameter as an Optimization Variable**, **GPU Acceleration** and **Building from
    Source** chapters were missing from it, so their links in the Overview did not open.
  - Both now include **Agent Workflow — Stock-Lens-Based Design** and **Sasian Design —
    Stock-Lens Triplet Pipeline**, which were in neither.
  - Links to a section of another chapter now jump to that section. In the PDF, links between
    chapters now work.
  - The Analyses Reference names the relative illumination operand correctly (`ILL`, not
    `RI`).

## 1.0.165 — 2026-12-12

### New

- **Binary 2 diffractive surfaces.** A new surface type: an even asphere carrying a rotationally
  symmetric diffractive phase φ = M·Σ Aᵢ (r/R)²ⁱ, up to 8 terms, as on hybrid refractive/diffractive
  lenses. Real rays are bent by the grating equation and gain the phase in their optical path, so
  OPD, MTF, PSF and the wavefront analyses include it; the paraxial data include its power, which
  scales with wavelength. Edited on the new **Diffractive** tab of the surface Properties dialog;
  each active term can be an optimization variable (also in the bulk parameter dialogs, family
  **Binary 2 phase**). CLI `surface diffractive`, MCP `set_diffractive`, API `SetDiffractive`.
  Read from and written to `.zmx` (`TYPE BINARY_2`).
  - **Optimization** of a diffractive lens runs on the native engine with analytic derivatives,
    for the phase terms and for the curvatures, thicknesses, conics and aspheric terms alike.
  - The GPU does not trace the phase, so the GPU searches leave a diffractive lens to the CPU.
  - Seidel and Buchdahl coefficients are not computed for a diffractive lens: the Seidel tab says
    so, and a merit function with Seidel, Buchdahl or PRMS operands stops with the same message.
    The Code V, OSLO, Optalix and Optiland exports refuse such a lens rather than drop the phase.
  - A new User Guide chapter, **Diffractive Surfaces (Binary 2)**, covers the surface, its
    tracing and wavelength dependence, designing a hybrid achromat, and optimization.

### Fixed

- **Edmund plastic hybrid aspheres in the stock catalog** (16 lenses) were stored without their
  diffractive phase, so they were analysed — and found by focal length — about 5–6 % long. They now
  carry it, and their catalog focal lengths are the nominal 9, 12, 15, 20 and 30 mm.
- **AOID, AOED, AOIR, AOER** (angle of incidence / exitance at a surface) returned 0 and so did
  nothing in a merit function. They now return the angle, in degrees or radians, with analytic
  derivatives.
- **RI on surface 1** (ray incidence angle) measured the ray leaving the last surface rather than
  the ray arriving at surface 1, on the native engine and the GPU.
- **WAVEX next to AOID, RI or Seidel-family operands**: the native engine applied the WAVEX tilt
  removal twice, which changed the value when some pupil points were vignetted at only some
  wavelengths (by up to a few hundredths of a wave).
- **PY and PL with an r² aspheric variable**: the optimizer's derivative of the paraxial ray
  height and angle ignored the r² term, which slowed convergence.
- **Seidel tab** showed a blank chart when the coefficients could not be computed; it now says why.
- **Lag after editing a lens cell**: the layout and spot-diagram views redrew far more slowly than
  needed on every edit (up to a few seconds on large lenses). They now redraw in tens of
  milliseconds.

## 1.0.164 — 2026-11-13

### New

- **Tolerancing** (Tolerancing ▸ Tolerancing…, CLI `tolerance`, MCP `ToleranceDefaults`,
  `ToleranceSensitivity`, `ToleranceMonteCarlo`). Tolerance sets in a plain text format, with a
  starting set at a shop grade; sensitivity, worst first; Monte Carlo of lenses drawn within the
  tolerances, each refocused, judged by RMS wavefront or MTF, with the MTF that half and 90 % of
  the lenses reach plotted per field. Compensators beside the back focus: any air space, and an
  element's decentre or tilt in its cell, each with an optional travel, solved together. The lens's
  pickups hold through every error and adjustment. Monte Carlo lenses can be saved as lens files
  that open and analyse like any other - every surface with its own thickness, each moved element
  between a pair of Coordinate Breaks whose second picks up the first - with a table of every
  trial. Each lens is judged at +y, +x, −y and −x by default, the lens turned about its axis to
  put its fields in each direction, and refocused for all four together. The window's tabs are
  Tolerances, Compensators and Settings, then the Report, Monte Carlo MTF and Trial lenses. A
  run counts its lenses and time as it goes, and **Stop** ends it early, keeping the lenses
  finished by then.
- **Element drawings** from a tolerance set (Tolerancing ▸ Drawings…, CLI `tolerance drawings`, MCP `ToleranceDrawings`): a
  sheet per piece of glass for the optical shop, to ISO 10110 or US practice (ASME Y14.18,
  MIL-PRF-13830B), with the section, centre thickness and edge diameter, each surface's radius,
  clear aperture, power and irregularity in fringes (a radius tolerance past what a test plate
  reads), tilt and coating, the glass with its n_d and ν_d tolerances, an asphere's sag table, the
  mount tolerances and a title block; written as one PDF, and an SVG and a DXF per element, with no
  outside library. A settings file holds the shop's classes, coatings and title block, and per
  element any value on the drawing in place of the computed one. The Drawings window lists each
  value beside what the tolerances give it, with the sheet as it will print; its settings are kept
  beside the lens, and the shop's part as defaults for every lens. The Tolerancing window keeps its
  set for the lens between openings, and the drawings start from it.
- **Field direction** (Analysis ▸ Field Direction, and on the 2D Layout tab): the analyses and the
  layout show a lens turned about its axis, to see its fields at +x, −y or −x - for a lens that
  is not rotationally symmetric, such as a Monte Carlo trial.
- **Zemax export of lenses that are not rotationally symmetric**: such a lens, a Monte Carlo
  trial among them, has each field written at +y, +x, −y and −x, as tolerancing judges it. The
  Zemax export and import now carry Zernike departures (as Zernike Fringe Sag surfaces) and glass
  offsets (as Offset solves). The Code V, OSLO and Optalix exports, whose files hold none of
  these, are offered only for a centred lens without Coordinate Breaks, Zernike departures or
  glass offsets (the CLI and MCP refuse one, and say why).
- **Optiland export of the same lenses**: Optiland has no Coordinate Break, so each surface is
  written where it stands, with its own decentre and tilt; a Zernike departure is written as the
  XY polynomial surface it adds up to with the surface's asphere terms; a glass offset as a
  tabulated glass, as LensHH-LT computes it; and each field at +y, +x, −y and −x for a lens that
  is not rotationally symmetric. A lens with none of these is written as before.
- **Coordinate Break** surfaces: decentre and tilt the frame for the surfaces after them. They
  come with Monte Carlo trials and imported tilted lenses, and are not added by hand. A lens with
  them is for analysis; the optimizers refuse it, and its structure is locked: values can be
  edited, but surfaces can't be inserted, deleted or changed in type (Lens Editor, CLI and MCP).
  Its rows are tinted in the Lens Editor so the lens surfaces stand out.
- **Zernike departure** on Standard and Even Asphere surfaces: Fringe Z1 to Z35 over a
  normalization radius, for irregularity (Surface Properties ▸ Zernike, CLI `surface zernike`,
  MCP `SetZernike`). Terms can be optimization variables.
- **Glass offset**: changes of Nd and Vd of a surface's glass, its partial dispersions kept, for
  melt data (Surface Properties ▸ Glass Model, CLI `surface edit index-offset= abbe-offset=`).

### Fixed

- Real ray aiming is about two and a half times faster: each ray's search for the stop reuses its slope
  rather than measuring it again at every step, and stops refining once it is a thousand times
  inside its tolerance. Results are unchanged (wavefronts agree to 1e-8 wave).
- With the object at infinity, the ray that sets the stop size real aiming aims at was stopped by
  clear apertures; a fixed aperture just inside the beam, as a tolerancing trial's stop can be,
  dropped aiming to the paraxial stop size, or switched it off. Apertures are now ignored for that
  ray, as they already were for a finite object.
- Refocusing a tolerancing trial started from a paraxial focus some millimetres off: it measured
  the back focus from the trial's last surface, which is not the lens's last once its elements are
  laid out between Coordinate Breaks. It now starts from the lens's own, and brackets the best
  focus before searching inside it; a focus that had moved past the first search range cost some
  20 extra evaluations. With the faster aiming, refocusing a trial of a real-aimed lens takes
  about a sixth of the time it did, to the same focus.
- A Monte Carlo runs half as many lenses at once as there are logical processors, about one per
  core: a core's second thread added no speed, and every lens in flight took longer to finish,
  so the first results came minutes into a run.
- The 2D layout drew an element laid out between Coordinate Breaks as boxes: each surface was
  joined to the row after it. An element is now drawn between its own two surfaces, and the planes
  and breaks a move is laid out with are not drawn as apertures.
- The 2D layout of a saved Monte Carlo or sensitivity trial drew stray ray segments over the lens:
  a ray was drawn to the planes that go back along a moved element and to its breaks, which it
  meets on its line extended, behind or beyond the glass. Those are no longer points on a drawn ray.
- The 2D layout, from surface 1, drew a short lead-in to each ray even where the object is in glass,
  as on the face of a Dyson relay's block - the lead-in stopped in the glass and the object was not
  drawn - or nearer than the lead-in, which then ran past it. Such a lens is now drawn from its
  object; any other lens is drawn as before.
- Seidel distortion (S5) and lateral colour (CT) on a surface the marginal ray meets along its
  normal - every surface of a Dyson relay, or a flat face in collimated light - read 0, or a
  value of the wrong sign; they are now computed in a form that holds there too. With an
  object-space NA aperture and the entrance pupil at infinity, the odd aperture terms came out
  negated. A Dyson relay's faces now show their distortion and lateral colour, cancelling between
  the two passes; other lenses' Seidel values are unchanged.
- Longitudinal aberration of a lens with its entrance pupil at infinity, such as a Dyson relay
  with an object-space NA: the pupil axis ran in mm up to about 1.7e8. Such a lens is now plotted,
  tabled and exported against the relative pupil, 0 to 1; other lenses keep their axis in mm.
- A lens turned about its axis by a Coordinate Break's tilt about z: the 2D layout drew its rays
  by their height along the turned frame, and ray aiming measured the stop there, so relative
  illumination read 0 at every field for a quarter turn. Rays, the pupil aberration fan and the
  aimed pupil are now taken in the frame the fields are given in.
- Longitudinal aberration of a decentred or tilted lens took each ray's focus where it crossed the
  axis; with the axial image off the axis, rays near the centre of the pupil read far out of
  focus. Each ray's focus is now where it crosses the axial chief ray.
- Lateral color now includes the axis, where a decentred or tilted lens already separates the
  colors. Relative illumination computes its field points in parallel.
- The optical path through a tilted Coordinate Break left out the ray's slide back to the tilted
  vertex plane, so wavefront, OPD, PSF and MTF read a tilt across the pupil as aberration.
- The working F/# behind the FFT and geometric MTF, the PSF and System Data was taken from the
  direction of the upper marginal ray alone. For a decentred or tilted lens, whose whole axial cone
  leaves at an angle, that added the cone's tilt: the MTF's frequency scale was off by several
  percent, more for a decentre along y than along x. It is now the angle between opposite marginal
  rays, unchanged for a centred lens.
- With the object at infinity and a tilted or decentring Coordinate Break as surface 1, the
  wavefront, OPD fan, Zernike, PSF and MTF read the break's tilt across the pupil as aberration.
- Distortion of a decentred or tilted lens counted the shift of the whole image as distortion; image
  heights are now measured from where the axial chief ray lands.
- The GPU differential-evolution searches now step aside for a lens with a surface the GPU does
  not trace (ABCD, Coordinate Break), instead of tracing it as a plane.

## 1.0.163 — 2026-10-28

### Fixed

- **.zmx import: Float by Stop Size.** The entrance pupil is now the paraxial image of the stop
  instead of twice the stop semi-diameter, which is right only when nothing stands before the
  stop. Cox's inverse telephoto came in at EPD 0.332 (F/2.86) where the stop's image is 0.2639
  (F/3.59), and its marginal rays failed with Real and Robust aiming. The EPD is fixed after
  import, and the import notes say so.
- **.zmx import: image-height fields** (FTYP 2 and 3) become the object angles or heights that
  reach them, instead of being read as angles.
- **Real ray aiming from a launch that fails.** When a ray's unaimed launch does not reach the
  stop (a 100° wide angle's 50° field totally reflects at surface 3), the aim now starts from
  the first launch that does. One sagittal marginal ray failed while its mirror image traced.
- **Field labels** in plots and lists take as many decimals as the field list needs, instead of
  one, so fields such as 0.0733° and 0.1464° no longer show as 0.1° alike.
- **Ray trace listing: the primary wavelength.** Only the primary wavelength is labelled
  "(primary)"; every wavelength used to be.

### Added

- **Why a ray failed.** A failed ray in the ray trace listing (CLI `analysis ray-trace`, the
  Single Ray Trace window, MCP `SingleRayTrace`) gives the surface and the cause: it missed the
  surface, was clipped by an aperture (with the ray's radius and the aperture's), was blocked by
  an obscuration, was totally reflected, or ray aiming did not converge.
- **CLI paraxial data to 10 significant digits** (`analysis paraxial`, and the fields in
  `system info`), instead of four decimals.

## 1.0.162 — 2026-10-12

### Added

- **Random Start Optimization** (Optimization menu, below Local Optimization). Copies of the
  current design, each with its variables randomized, get a short optimization (the screen);
  the best of them then get a full one (the polish), and the distinct best designs are shown
  as cards. A variable with a minimum and a maximum is drawn within them, uniformly or within
  a percentage of the range about its current value; every other variable takes a random step
  whose size is set per type (curvature, thickness, conic, model glass). Substitute glasses
  draws each design's catalog glasses from a chosen catalog. The first design is the current
  design itself, so the result is never worse than the local optimum you started from.
  Defaults: 50000 designs, a 30-iteration screen, the best 10% polished for 6000 iterations,
  glasses substituted from CoreSet28. MCP: `random_start_start`.
- **Sign-Pattern Search (from plates).** For a lens of nearly parallel plates. Each design
  bounds every variable curvature to one sign and starts from weak curvatures of those signs;
  every pattern of signs gets an equal share of the designs, so the search covers different
  lens forms instead of letting every start fall into the same one. Options: substitute
  glasses from a catalog, screen every design briefly and polish the best, start model
  glasses at a random Nd and Vd, and start thicknesses at random values. MCP:
  `sign_pattern_search_start`.
- **Replace Model Glass.** Turns an optimized model-glass design into one with real glasses,
  one element at a time, the most powerful first. For each glass, the catalog glasses nearest
  the model glass on the Nd–Vd map are tried with the element's power kept, every candidate
  is optimized with the remaining model glasses still variable, and the best designs are
  carried on to the next glass. MCP: `replace_model_glass_start`.
- **Glass Map Catalog** (Editors → System…). A curated catalog of the glasses you consider
  usable, saved in `.lhlt`. The GMAP operand keeps model glasses inside the region of the
  Nd–Vd map its glasses occupy, and Replace Model Glass draws its glasses from it by default.
  MCP: `set_glass_map_catalog`.
- **GMAP operand.** Keeps the model glasses of a range of surfaces inside the Glass Map
  Catalog's region of the Nd–Vd map. It is zero inside the region, grows with the distance
  outside it, and has an exact derivative, so it runs on the native engine with analytic
  derivatives.
- **Zernike Coefficients tab** (Analysis menu). Standard (Noll, up to 231 terms) or Fringe
  (37 terms) coefficients at a chosen field and wavelength, with the P-V, RMS and fit
  residual; Copy Table and Export Text.

### Improved

- **Model-glass variables on the native engine.** Nd, Vd and dPgF variables now run on the
  native engine with analytic derivatives, which makes model-glass optimization much faster.
  Bounded model-glass variables are now handled on the native engine as on the C# engine, and
  the NDT, VDT and DPGFT operands now have their analytic derivatives there too.
- **Zernike coefficients.** On the test lenses, the coefficients now agree with an
  independent reference calculation to within a millionth of a wave, at every field and
  wavelength.
  - **Where the fit is made:** at the pupil points where the wavefront is traced, rim
    included.
  - **Reference at each wavelength:** each wavelength's coefficients refer to its own chief
    ray, so its tilt terms describe its wavefront about its own image point. The wavefront
    map and OPD fan still refer every wavelength to the primary chief ray.
  - **Term sets:** the 37-term Fringe set and Standard sets beyond 37 terms return every
    coefficient, and Standard terms 23–28 follow the Noll order.
  - **When a fit cannot be made**, the tab, CLI and MCP say so instead of reporting zeros.
- **Afocal lenses.** The wavefront of an afocal lens is now measured on a plane
  perpendicular to the chief ray through the exit pupil, and its tilt is kept in the
  wavefront map and OPD fan. On two test telescopes, every ray agrees with an independent
  reference calculation to within a few hundred-thousandths of a wave. Afocal designs will
  see larger changes than focal ones. This applies to the wavefront map, the OPD fan, the
  Zernike coefficients and the wavefront merit operands, on both engines.
- **FFT PSF scale.** The image-plane pixel size now follows the pupil's sampling exactly.
  The PSF's scale changes by about one part in the pupil grid size (1.6% at 64).

## 1.0.161 — 2026-10-05

### Changed

- **Reflect bounds now hold a variable on its bound.** With Bound Handling set to Reflect, a
  variable the optimizer pushed against one of its bounds was folded back inside at every
  step. The next step pushed it out again and it was folded again, gaining a sliver of merit
  each time, so the optimization rarely met its convergence test and ran to its iteration
  limit. Now a step that would cross a bound stops on it. A variable on its bound whose
  improvement lies outside its range is held there while the other variables are optimized,
  and it is released as soon as the improvement points back inside. This applies to local
  optimization and to every optimizer built on it: Multistart, Global Search, basin hopping
  and the DE polish.

  The result is a large improvement for constrained optimization with Reflect bounds.
  Optimizations converge instead of running to their limit, and they reach much better
  designs with every variable inside its bounds. Hard thickness bounds can now do the work of
  CT/CTG/CTA penalty operands. Sigmoid bound handling is unchanged.

### Improved

- **Wavefront (OPD) refinements.** These changes make each ray's OPD more precise. Most
  designs will see differences of a few thousandths to a hundredth of a wave. Designs far
  from focus, or with steep chief rays, will see more.
  - **The reference sphere.** OPD is measured where each ray crosses the reference sphere
    centred on the chief ray's image point. That crossing is now computed exactly for every
    exit-pupil position. The sphere's radius is now measured along the chief ray instead of
    along the axis.
  - **Agreement.** On the test lenses, every ray's OPD agrees with an independent per-ray
    reference calculation to within a few millionths of a wave.
  - **Where it applies:** the wavefront map, the OPD fan and the wavefront merit operands, on
    both engines.
- **Ray aiming at a finite object.** With real ray aiming and an object at a finite
  distance, rays are now aimed at the real stop as seen from the object point. The stop's
  size is now found from the object point too; it used to be found with a ray parallel to
  the axis.
- **Entrance pupil behind the object.** On lenses whose entrance pupil lies behind the
  object, as on some microscope objectives, every pupil ray now starts toward the lens. Their
  wavefront has the expected sign.
- **Skew-ray aiming.** Real ray aiming now solves both pupil coordinates together. A few skew
  rays near the pupil edge that could fail to aim, and were counted as vignetted, now trace.

## 1.0.160 — 2026-10-04

### Fixed

- **The native engine stopped early under Reflect bounds.** With Bound Handling set to
  Reflect, a variable that crossed one of its bounds had the sign of its derivative turned
  over in the native engine's Jacobian, so the local optimization stepped it the wrong way,
  found no improvement and stopped ("no descent at any damping") far from a minimum. Every
  optimization on the native engine — local, Multistart, Global and basin hopping — was
  affected once a variable reached a bound. On a Cooke triplet started from parallel plates
  with its curvatures bounded at zero, the median of 1800 optimized designs now reaches a
  merit of 8.5 where it stopped at 68, and 163 get below 0.5 where 2 did. The C# engine was
  not affected, nor was Sigmoid bound handling.
- **Stock-lens descriptions.** 5,732 lenses had no useful description: almost every Thorlabs
  lens read "ABS.COM", the end of the disclaimer in its file, and Ross Optical's were empty.
  A lens's description is now the vendor's own text where the file has one, as Edmund's do,
  and its name otherwise ("LA4464-AB, Plano-Convex - UV Fused Silica Lens, with AB coating").
- **Stock-lens diameters are the part's diameter.** The catalog listed the entrance-pupil
  diameter, which the vendor sets to the clear aperture or to a laser beam: a 1" lens read
  22.86 mm and a 25.4 mm axicon 2 mm, so a search on diameter missed parts. It is now the
  part's outer diameter. Matching stock lenses to a design still requires the clear aperture
  to cover the design's beam.
- **Stock lens titles kept a lost Ø, µ or ° sign.** The catalog's names were repaired in
  1.0.159, but 924 lens files still showed a replacement character in their title, which is
  what a stock lens inserted into a design is called. They now have the sign.

## 1.0.159 — 2026-10-02

### Changed

- **One pupil for every analysis.** The pupil the Relative Illumination analysis measures —
  verified against closed-form answers in 1.0.157: the transmitted cone at the image point,
  about the image surface's normal, each ray referred to the image point — is now the pupil
  the diffraction MTF, the FFT PSF and the geometric MTF use too. Each used to size the pupil
  its own way, and none of them the verified way.
  - **Ray aiming.** Relative illumination always aims at the real stop, as before. The MTF
    and PSF follow the lens's ray-aiming setting, because their wavefront does: the
    wavefront and the pupil that scales it must be the same one.
  - **FFT MTF** (and MTF vs field and through focus). The off-axis pupil scale came from
    four edge rays of the paraxial pupil, and fell back to a round pupil whenever one of
    them was vignetted — which is most full-field points of a vignetted lens. It now comes
    from the whole transmitted pupil. On axis nothing changes.
  - **FFT PSF.** Off axis the pupil is stretched differently in the tangential and sagittal
    directions, so the image-plane pixel is too; one axial pixel size was used for both at
    every field. The PSF is now resampled onto the image plane's own square pixels, so its
    scale — and the reported pixel size — is right off axis. On axis nothing changes.
  - **Geometric MTF.** The diffraction cutoff and limit off axis come from the same pupil,
    not a paraxial cos θ estimate.
- **The ILL operand runs on the C# engine.** The native ILL still used the relative-
  illumination calculation 1.0.157 replaced, and disagreed with the analysis — 0.855 where
  it reads 0.901 on a double Gauss at full field, and 1.000 at every field of a lens on a
  curved image where it reads 0.356. An optimization with ILL in its merit function now
  evaluates it exactly as the analysis does, on the C# engine; the optimizer's engine note
  says so.

### Fixed

- **Obscured systems had no analyses (1.0.157–1.0.158).** Any design with a central
  obstruction — a Cassegrain, Ritchey-Chrétien, Houghton, Schmidt-Cassegrain — gave an
  empty wavefront map, a spot RMS of 0 and an MTF of nothing, and the optimizer's
  chief-ray operands failed on it. 1.0.157 made the obstruction block light, as it should,
  but it blocked the chief ray too, and every analysis measures from the chief ray. The
  chief ray is now a reference that passes the obstruction; every other ray inside it is
  still blocked. A `.zmx` import also clipped the obstruction's surface at its mechanical
  radius (MEMA), which the file sets to the obstruction's own size, so no ray
  outside it got through either; that radius no longer clips there. Both engines.
- **The optimizer penalized an obscured design for its own obstruction.** A ray stopped by a
  central obscuration or a central hole was treated as vignetting: penalized on axis
  always, and at every field with Penalize Vignetting on. Off axis an obstruction away
  from the pupil casts its shadow off centre, onto pupil samples the merit expects to
  pass, so the merit of a Schmidt-Cassegrain or a Houghton with Penalize Vignetting read
  above 10⁵ for an obstruction no design change can remove. A ray an obscuration stops is
  now dropped from the merit without penalty, on axis or off; vignetting by an outer
  aperture is penalized as before. Both engines.
- **A `.zmx` dummy surface with a tiny fixed size blocked the whole beam.** Some designs hide
  a flat dummy surface in the layout by giving it a fixed semi-diameter and mechanical
  radius of 1e-6 mm, with no aperture on it; the importer turned both into clear apertures,
  and no ray got past. A Maksutov, for one, had no analyses at all. In a `.zmx` file only an
  aperture blocks light, so a flat surface with air on both sides, that is not the stop and
  carries no aperture, now imports with an automatic semi-diameter and no mechanical clip.
  Lens surfaces keep their fixed semi-diameters.
- **`.zmx` import: a part's mechanical size clipped rays, and could change the pupil.** The
  mechanical semi-diameter (MEMA) was read as a clear aperture, so wherever it was smaller
  than the beam it vignetted, and where a surface had both, it replaced the real clear
  aperture (CLAP). It is now a drawing-only mechanical semi-diameter: the layout draws the part
  to it and the `.zmx` export writes it back, but it never stops a ray. Separately, the stop's
  clear aperture replaced the file's entrance pupil diameter even when it was larger, which
  widened the pupil: a Ritchey-Chrétien imported with a 160 mm pupil instead of 150 and lost
  44 % of its axial rays, and several Thorlabs and Edmund stock lenses were imported with a
  pupil wider than their clear aperture. It now narrows the pupil only. `.lhlt` files now
  keep the clear and mechanical radii; a clear aperture was lost on save.
- **FFT MTF cut-off frequencies are each field's own.** The tangential and sagittal cut-off
  frequencies printed for each field are now where that field's MTF actually ends: the
  on-axis cut-off times the width of the field's transmitted light cone in each direction —
  the same cone behind the Relative Illumination analysis's effective F/#, so vignetting
  narrows it. The polychromatic MTF printed the on-axis cut-off at every field; the
  monochromatic one used the pupil's scale, which on a vignetted field overstated the
  tangential cut-off about twofold (0.81 of the on-axis value where the clipped cone reaches
  0.42, on a vignetted Cooke triplet at 20°). The polychromatic cut-off also now comes from
  the shortest wavelength that carries weight; a wavelength weighted 0 used to set it. The
  MTF curves and the plotted diffraction limit are unchanged.
- **Optalix: a mirror inside glass lost its glass, both ways.** In Optalix a glass named
  on a mirror (`SUT SM`) is the medium the light goes on in after it — the one it came
  in: a Mangin mirror is `SUT SM` with `GLA BK7`, as every such file among Optalix's own
  examples writes it. The importer took that glass for the surface's own and lost the
  mirror: Optalix's `43-84_Mangin-mirror.otx` opened with its mirror as a refracting
  surface into BK7, and an effective focal length of 0. The exporter wrote no glass on a
  mirror, so in Optalix the reflected light went on in air, and any lens reflecting
  inside glass came out with the wrong focal length there. The importer now reads the
  glass on a mirror as its medium and keeps the mirror; the exporter writes the medium's
  glass — catalog or model — on a mirror that sits in glass, and none on one in air.
  The same change, made in AberrationCalculator's Optalix writer, was checked in Optalix:
  five ghost layouts, three of them reflecting inside glass, give the focal lengths
  LensHH-LT does.
- **Optiland import put every object at infinity, and read an object NA as an EPD.** A
  lens at a finite conjugate came in as another lens. The object is now at its distance:
  Optiland writes a finite object at z = −d with the first surface at 0, and an object at
  infinity at z = −∞; an explicit thickness wins, and with none and no separation from
  the first surface the object stays at infinity as before. An `objectNA` aperture is now
  an object-space NA; it fell through to an EPD of the same number.
- **Stock lens Edmund 13-589 (A61) had no glass in its window.** Its 1.2 mm window is a
  model glass in Edmund's file (nd 1.57, no dispersion), and the catalog kept only the name
  `___BLANK`: the window was air, the back focus read −0.438 mm where the lens focuses at
  −0.002 mm, and OSLO export failed. The window now has its glass, and the catalog
  database its back focus and a resolved status.
- **144 stock lenses never appeared in a stock-lens search.** Their glasses — ZnSe,
  germanium, silicon, MgF₂, D-LAK6M and H-ZLAF52_MOLD — were added to the glass catalogs
  after the lenses were imported, but the catalog still marked them unresolved, and search,
  stock matching and the Sasian design search only take resolved lenses. Re-checked, every
  glass now resolves and their stored focal lengths already match a fresh calculation, so
  they are now marked resolved. Fourteen remain unresolved, for want of their glass: ten
  Thorlabs GRIN lenses (SLW-1.8) and four 110V lenses (VIG06).
- **Stock lens names lost their Ø, µ and ° signs.** 927 names in the stock-lens catalog,
  almost all Thorlabs, showed a replacement character where the vendor's file had the
  sign: "�25.4 mm", "1.65-3.0 �m", "Axicon 0.5�". The vendors' files arrive with the
  character already replaced, so it is restored from context — the diameter sign before a
  number, micro before a metre, degrees after an angle — and the catalog build now does
  the same. Three lens titles are repaired likewise. Eighteen Edmund descriptions ending
  "CTD TS" + the lost character (TECHSPEC with ® or ™ — the text cannot say which) now end
  in a bare "TS", as Edmund's other descriptions do.
- **OSLO export dropped an r² aspheric term.** OSLO's standard asphere starts at r⁴, so the
  term was left out and OSLO opened another lens. A surface with one is now refused with a
  message naming it, as the Code V and Optalix exporters already did.
- **OSLO export could still end the `LEN NEW` name in a number.** Numbers were dropped from
  the name before it was cut to 32 characters, and the cut could make a new one:
  "POSITIVE DOUBLET; 26.50MM DIA; 100.00MM EFL" became "…; 26.50MM DIA; 1", which OSLO
  reads as the surface count. Numbers are now dropped again after the cut.
- **OSLO export put a finite object on the wrong side of the axis.** A field angle at a
  finite object became `OBH = +d·tan θ`, but OSLO's OBH is the object point's y, and a
  positive field angle comes from an object below the axis. Every image opened mirrored in
  OSLO. OBH is now where the ray trace starts the chief ray: negative for a positive angle,
  or positive when the entrance pupil lies before the object. OSLO import also dropped a negative `ANG`,
  leaving only the on-axis field; it is now read by its size, as `OBH` already was.
- **Optiland export wrote an object-space NA as an EPD.** It now goes out as Optiland's
  `objectNA`, so a finite-conjugate lens exports and imports back unchanged.

## 1.0.158 — 2026-09-25

### Fixed

- **Optiland export let Optiland choose the glass, and it often chose another.** Each glass
  went out as a bare name with `robust_search`, so Optiland took the nearest name from any
  catalog. Of the glasses in the shipped catalogs, 96 Schott and 146 Sumita names opened
  as a different glass that way, among them BK7 as N-BK7 (Optiland files N-BK7 under a
  "BK7" group of equivalents). Hundreds of names were not in Optiland at all, and a model
  glass went out as a name Optiland could not know. Export now writes each glass's own
  data: a folder `<lens>_glass` beside the `.json` holds Optiland user catalogs
  (`lenshh-schott`, `lenshh-model`, …), one refractiveindex.info `.yml` per glass. All
  thirteen AGF dispersion formulas and the model glass are written exactly. The lens file
  names each glass with its catalog and `match_policy: "strict"`, so Optiland either uses
  exactly LensHH-LT's glass or stops with an error naming the missing catalog. The export
  also installs the catalogs in `~/.optiland/catalogs/`, where Optiland reads them, so the
  lens opens in Optiland on the same machine with no further step; the copy only adds to
  the `lenshh-` folders. Checked in
  Optiland 0.6.2: every glass of every shipped catalog (1838) gives LensHH-LT's index,
  and so does every sample lens.
- **Optiland import turned most materials into air.** Only a `Material`'s name was read.
  Now:
  - a `Material`'s catalog goes into the lens's catalog preference, ordered so each glass
    resolves to its own catalog;
  - a `MaterialFile` is the glass its file names;
  - an `AbbeMaterial`, a constant-index `IdealMaterial` and an exported model glass become
    model glasses.

  What does not carry over exactly is listed after the import.

- **An OSLO file LensHH-LT wrote could open in the wrong colour.** OSLO has no
  primary-wavelength keyword: its primary is wavelength 1, the first entry on the `WV`
  line. The exporter wrote the wavelengths in the order they were stored, so a lens
  stored F, d, C with d primary was written `WV 0.48613 0.58756 0.65627` and opened in
  OSLO — and read back into LensHH-LT — as an F-line lens: on a Kingslake double Gauss,
  EFL 100.1859 instead of 100.0039, and the full-field chief ray at 24.9457 instead of
  24.9495. The exporter now writes the primary first and the rest short to long, which
  is OSLO's own middle, short, long order (d, F, C for the usual three), with each
  weight kept beside its wavelength. The importer already took the first wavelength as
  primary and is unchanged. OSLO files exported by earlier versions should be exported
  again, or have the primary moved to the front of the `WV` line (and its weight on
  the `WW` line) by hand.

- **OSLO export wrote a different lens in seven more ways, and now writes what OSLO
  itself writes.** Each was checked against a file OSLO 6.6 saved:
  - *Any aperture that was not an entrance-pupil diameter went out as `EBR 5`*, with no
    warning: the Topogon, F/6.3 at EFL 66.04, arrived as F/6.6. An F-number is now
    converted to the entrance beam radius, and a finite object gets its object-space
    NA (`NAO`), converted from an EPD or F-number when need be.
  - *A finite object's field went out as an angle.* It is now its object height
    (`OBH`), converted from a field angle when need be.
  - *A curved object surface lost its radius.* It is written on surface 0.
  - *An ideal lens was dropped*, leaving a flat surface with no power. It is now OSLO's
    perfect lens (`PFL`, and at a finite conjugate the magnification `PFM`).
  - *A model glass was not written*, so the surface went out as air unless a catalog
    glass had been substituted first. It is now `GLA MOD` with its index at each
    wavelength, as OSLO writes one.
  - *Every semi-diameter went out as a checked aperture*, so an exported lens vignetted
    where its source did not: the vignetted Cooke triplet lost light at its automatic
    second surface. Only an aperture that clips is now checked — a fixed semi-diameter,
    or an automatic one held under 100 %. The others go out not checked (`AP`), which
    OSLO uses to draw the surface and never to block a ray; left to OSLO's own solve, a
    wide-angle lens's surfaces drew as circles, their paraxial heights exceeding their
    radii. An automatic stop is left to OSLO, which sizes it from `EBR`.

  - *A number in the lens's name could stop OSLO opening the file.* OSLO reads a
    number standing as a word in `LEN NEW "…"` as the surface count: a lens named
    "Ideal lens, curved image R 200" was refused with "Maximum number of surfaces
    is 10". Such words are left out of `LEN NEW`; the full name is kept in `SNO1`.

  The importer reads all of these, as OSLO writes them, and reads an aperture OSLO does
  not check (`AP` without `CHK`, which never blocks a ray there) as an automatic
  semi-diameter rather than a fixed one. The conversions use C# paraxial traces, so the
  export is the same whether or not the engine is activated.

- **Optalix export wrote a different lens, and import misread Optalix's own files.** Both
  now follow what Optalix writes, surveyed across the 1019 lens files that ship with it
  and its reference manual:
  - *The aperture went out as `EPD` with whatever its value was*: an F/6.3 lens got an
    entrance pupil 6.3 mm across, an object NA of 0.05 a pupil of 0.05 mm. It is now
    `EPD`, `FNO` or `NAO` as the lens states it (an F-number at a finite object as the
    EPD it gives).
  - *Object heights went out as `FTYP 0`*, which is not an Optalix field type; they are
    `FTYP 2`, and import reads 2 as object heights.
  - *Ray aiming went out as `RAIM 0` and then `RAIM 2`.* It is one line: 1 for the
    paraxial pupil, 2 for the real stop (Optalix's default), 3 for a telecentric object
    space. Import read 1 as real aiming and knew no telecentric mode.
  - *An ideal lens was dropped.* It is Optalix's lens module, a pair of `SUT L` surfaces
    with its power in `LMOD`, and import reads a pair back as one ideal lens.
  - *A model glass was not written*, so the surface went out as air. It is Optalix's
    fictitious-glass code (1.6201 / 60.4 as `6201.604`), or its index at each wavelength
    (`PRI`) where the code cannot carry it; import reads both.
  - *Optalix's apertures do not block rays unless the surface is marked `FH 1`*, which
    was never written: an exported lens was not vignetted in Optalix where its source
    was. Clipping apertures are now marked. Import took every aperture as clipping, and
    now takes only the marked ones — about 10,600 apertures in Optalix's examples are
    automatic.
  - *A mirror went out as a bare `SUT M`*, with no base type; it is `SM`, or `AM` when
    aspheric. `ASP` has Optalix's ten values, and a surface with an r² term, which
    Optalix's even asphere has no place for, is refused rather than written without it.
  - *`PIM 0`* keeps the image where the lens puts it.

  All 1019 of Optalix's example lenses import without error.

- **Code V export wrote a different lens, and import misread Code V's own syntax.** Both
  now follow what Code V writes, as Zemax's Code V-to-OpticStudio converter reads it:
  - *Any aperture that was not an EPD went out as `FNO` with its value*: an object NA
    of 0.25 became F/0.25. It is now `EPD`, `FNO` or `NAO` as the lens states it (an
    F-number at a finite object as the EPD it gives); import reads `NAO`.
  - *Object heights went out as field angles (`YAN`).* They are `YOB`, and import reads
    `YOB`.
  - *A model glass went out as `AIR`.* It is Code V's fictitious-glass code (1.5168 /
    64.17 as `516800.641700`), or a private glass (`PRV`) with its index at each
    wavelength where the code cannot carry it. Import reads both, and MIL codes
    (`517.642`).
  - *An asphere went out as `ASP` followed by `CON`*, and `CON` makes the surface a plain
    conic in Code V, so its terms were lost there. It is `ASP` with its `K` and `A`..`G`
    lines, as Code V writes it; a conic alone is `CON`. A surface with an r² term, which
    Code V's asphere has no place for, is refused.
  - *An ideal lens went out as a flat surface in air.* A `.seq` file cannot carry one,
    and the export now says so rather than writing a different lens.
  - *Import took only the first command on a line*: in `S 50 5 SK16 ; CIR 10` the `CIR`
    was lost, and a line continued with `&` was cut short.
  - *Import ignored an asphere's terms* when they were on their own lines under `ASP`,
    as Code V writes them, and read the surface as a plain conic.
  - *Import took Code V's infinite object distance (`0.1E+14`) as a finite one*, and
    read Optalix's `FTYP` rather than Code V's field commands. Curvature mode (`RDM N`),
    `TITLE`, quoted glass names and the surface-specific forms (`THI S3 10`) are read.
  - What a `.seq` file holds that this lens cannot — tilts and decenters, special and
    toroidal surfaces, zoom data, image-height fields, vignetting factors — is listed in
    a **Not imported** message after the import, with the Code V surface each was on
    (and printed by the CLI's `file import`), and kept in the lens's notes.

  Checked in OpticStudio 2022 R2: a Cooke triplet with a model glass and an even asphere,
  exported here and opened with OpticStudio's Code V converter, arrived with every
  surface, glass, the stop, the asphere terms, wavelengths, primary and fields intact.

- **Glasses from catalogs LensHH-LT doesn't ship now import, with the right index.** The
  engine evaluated six of the thirteen AGF dispersion formulas, and one of those
  (Sellmeier 2) wrongly. A glass given by any other formula was traced with its nd at every
  wavelength, so it had no dispersion at all. OpticStudio's own HIKARI, NIKON-HIKARI, LZOS,
  INFRARED, BIREFRINGENT and AMTIR catalogs use those formulas. All thirteen now reproduce
  OpticStudio's index exactly (checked on real HIKARI, LZOS and BIREFRINGENT glasses). The
  catalog tools' own copies of the formulas, which got Sellmeier 2 and Extended 2 and 3
  wrong, now use the engine's. When a `.zmx` uses a glass from a catalog on its `GCAT` line
  that isn't loaded, the catalog is found beside the lens or in `Documents\Zemax\Glasscat`,
  copied into `Documents\LensHH-LT\Glass` and loaded. That includes the `CODEV_CONVERTED`
  catalog OpticStudio's Code V converter writes.

- **Two catalog glasses sat at the wrong place on the glass map.** A catalog lists each
  glass's nd and Vd, and separately gives the dispersion data the index is computed from.
  In CDGM's H-TK9 and HOYA's MC-TAF115 the two disagree: H-TK9 lists 1.587 / 75.9 (another
  glass's values) where its data and its MIL code give 1.621 / 60.3, and MC-TAF115 lists
  1.777047 where its data gives 1.770473. Tracing used the data. But snapping a model glass
  to the closest real glass, glass substitution in optimization, and the glass filters and
  catalog tools used the listed values. So a design asking for about 1.587 / 75.9 could be
  offered H-TK9. When a catalog loads, a listed nd or Vd that differs from the glass's own
  data by more than 10⁻³ or 0.5 now takes the data's value. This also corrects the nominal
  Vd of CaF₂ (93.6 → 95.0) and sapphire (78 → 72.3) in the MISC catalog. Rounded listings
  (Sumita's one-decimal Vd) and infrared or laser-line materials are left as listed.

- **OpticStudio table glasses (`.ZTG`) import.** A `.zmx` names a table glass by its file
  (`GLAS NAME.ZTG`), and the name was kept as a glass nothing could resolve. The file is
  now found beside the lens or in `Documents\Zemax\Glasscat` and converted. A table of six
  or more points becomes a glass in the user's TABLE catalog
  (`Documents\LensHH-LT\Glass\TABLE.AGF`, loaded at every start), with the Schott formula
  fitted to it (about 10⁻⁶ for real glass across the visible; OpticStudio's own
  `TABLETEST.ZTG` to 6 × 10⁻⁸). A shorter table becomes a model glass through its points.
  That covers the three-point tables OpticStudio's Code V converter writes, and it recovers
  a model glass LensHH-LT exported exactly. The import lists what it converted, and names
  any table it could not find.

- **A new model glass: the LensHH-LT model.** A model glass (nd, Vd, ΔPgF) was computed
  with a formula fitted to Schott catalog data. It is now the LensHH-LT model:
  - The form is Conrady's dispersion formula, with its constants set by the glass's nd,
    Abbe number and g–F partial dispersion.
  - ΔPgF is measured from Schott's normal line (TIE-29), P_gF = 0.6438 − 0.001682·Vd, so
    a catalog glass's ΔPgF agrees with the value Schott publishes.

  Designs saved with model glasses will trace slightly differently, by up to about
  4.5 × 10⁻⁴ in index at 0.4 µm for a low-Vd glass and much less across the
  mid-visible.

- **A Zemax lens with its stop on a mirror imported as a different lens.** The
  stock-lens rule — which inserts a stop in air ahead of a stock lens whose stop sits
  on its first glass surface — took a mirror for glass. A paraboloid imported with its
  stop moved off the curved mirror to a flat surface at its vertex, its image surface
  given a fixed semi-diameter, and ray aiming turned off; at 0.5° the relative
  illumination moved by 2 × 10⁻⁴. A stop on a mirror now stays on the mirror. Stock
  lenses import as before.

## 1.0.157 — 2026-09-22

### Fixed

- **Relative illumination was measuring the wrong quantity.** Illuminance at an image
  point is the projected solid angle of the cone arriving there: the area of the
  transmitted pupil in image-space direction cosines, taken about the **image
  surface's normal** at that point, with each ray's direction taken as seen **from**
  the image point. Four parts of that were wrong.

  The polygon was built from direction cosines about the **z axis**, so on a curved
  image the surface's shape dropped out entirely — an ideal f/5 lens with a +200 mm
  image surface read 0.5670 at 30° where the answer is 0.3558, and the same lens with
  a −150 mm surface read 0.5670 where the answer is 0.7852. Raw ray directions were
  used, with no reference-sphere correction: an aberrated ray does not pass through
  the image point, so its own direction describes the cone somewhere else. Rays were
  confined to the **paraxial** entrance pupil with no aiming, cutting off the off-axis
  pupil growth that lets a wide-angle lens beat cos⁴ — and making the answer depend on
  the file's ray-aiming setting, which has nothing to do with radiometry. And the
  transmitted area was found by one outward search per azimuth, which assumes the
  region is star-shaped about the chief ray.

  Measured against closed-form answers: the two curved-image lenses now read 0.3558
  and 0.7852, a Kingslake double Gauss 0.9009 at 14° (was ~0.872), a Topogon 0.3517 at
  35° (was ~0.373), a vignetted Cooke triplet 0.3333 at 20° (was 0.3430), and a lens
  with a curved **object** 0.8504 at 60 mm (was ~0.901).

- **A central obstruction blocked no light.** The obscuration radius was stored on the
  surface, read only to decide whether the semi-diameter should clip, and never
  consulted again — so an obstruction was invisible to every ray-based analysis, and
  an obscured pupil was measured as a full disk. It now blocks rays. Relative
  illumination on an ideal lens with a 4 mm obstruction reads 0.6472 at 30° where it
  used to read 0.5670.

- **Every clear aperture acted 0.5 % oversize.** The clip test carried a 1 % slack on
  r² with no stated reason, so an aperture of radius *R* passed rays out to
  *R* × 1.005. Where vignetting sets the off-axis beam that is light the lens does not
  transmit — three quarters of the relative-illumination error on a vignetted Cooke
  triplet. The slack is now round-off relief only.

- **A deep meniscus could refract a ray on the wrong hemisphere.** The conic
  intersection took the root nearest the vertex plane without checking which sheet of
  the conic it landed on. For a ray leaving a stop near the centre of curvature that
  root is on the far hemisphere, and the ray was refracted at a surface point the lens
  does not have.

- **The exit-pupil position was wrong for a finite conjugate with the stop first.** The
  calculation took a shortcut that only holds when the object is at infinity, so on a
  finite-conjugate design whose stop is the first surface it reported a position that
  is not the exit pupil at all.

- **An `ILL` merit operand and the relative-illumination plot could disagree.** They
  were two independent implementations of the same measurement. The operand now
  evaluates the analysis itself, so the number you optimize against and the curve you
  check it on cannot drift apart. (`ILL` is still normalized to the axis and the plot
  to the brightest field; that difference is deliberate.)

### Changed

- **Vignetting factors are now the vignetting model.** When a field's factors remap the
  pupil, the rays they describe are no longer re-tested against the clear apertures —
  that counted the same vignetting twice. Two cases still clip: designs with
  **Penalize Vignetting** on, where being shown the vignetting is the point, and
  on-axis fields, which never carry factors.

## 1.0.156 — 2026-09-20

### Fixed

- **An `A2` aspheric coefficient reached nothing but the ray trace.** On an Even Asphere
  surface, putting a value in `A2` left the reported effective focal length, back focal
  length, pupils, Petzval sum and every Seidel and Buchdahl coefficient exactly where they
  were — while the rays bent differently. The program was analysing one lens and tracing
  another.

  `A2` multiplies `r²`, and so does the conic term. That makes it a change of **curvature**,
  not a figuring term: the sag expands as `z = (c/2 + A2)·r² + …`, so a surface with base
  curvature `c` and a non-zero `A2` has a *vertex* curvature of `c + 2·A2`, and it is the
  vertex curvature that sets the surface's power. Every routine that formed a paraxial
  power read the base curvature instead and discarded the term. The real ray trace uses
  the true sag, so it had the surface right all along — which is what made the disagreement
  possible rather than merely wrong.

  On a 78 mm singlet, an `A2` of 1E-04 on the front surface moves the focal length to
  77.42 mm and the spherical sum `S1` from 5.537E-03 to 5.503E-03. Before this release
  both numbers were reported unchanged.

  Three consequences beyond the displayed numbers. The Seidel aspheric term measures a
  surface's departure from the sphere the paraxial trace used, so it had to be
  re-referenced to the vertex sphere — it was measuring the `r⁴` departure from the wrong
  one. The Buchdahl route is fixed the same way, through an explicit conversion to the
  equivalent vertex sphere; it previously documented the `r²` term as "not handled" and
  raised an internal flag that nothing in the product ever read, so the limitation it
  announced reached no user. And the optimizer's analytic derivative of focal length with
  respect to `A2` was identically zero, so an `A2` variable could not be driven against a
  focal-length target at all.

  Nothing changes on any design without an `A2`. The correction is arranged so that it is
  bit-for-bit zero there — not merely small — and that is pinned by its own tests, as is
  the equivalence that finds the bug: one surface written two ways, as `(c, A2)` and as the
  shifted sphere `c + 2·A2` with compensating figuring, must give one answer.

- **An OpTaliX file with an `A2` term could import at the wrong aperture.** When the file
  carries no aperture keyword, the entrance-pupil diameter is backed out from a paraxial
  axial ray. That ray used base curvatures, so an `r²` term on any surface ahead of the
  stop produced the wrong EPD for the whole design — from an import that reported no
  problem.

### Changed

- **The Even Asphere surface is now documented.** The user guide gives the sag equation and
  says plainly that `A2` sits on the same power of `r` as the conic, so it moves the focal
  length while the **Radius** column still shows the base radius you typed. It also notes
  that `A2` duplicates the radius as an optimization variable — two knobs for one degree of
  freedom — so aspheric terms should normally start at `A4`.

## 1.0.155 — 2026-09-14

### Fixed

- **A merit function carrying `LCF` would not optimize at all.** It failed with a
  derivative error while the Preview button reported "Native Analytic" — so the one
  place built to tell you which engine will run was telling you the wrong thing, and
  removing the operand was the only way to find out why. `LCF` had no native analytic
  derivative; the native engine declined, and the decline surfaced as a failure rather
  than as a fallback.

  Rather than route `LCF` to finite differences, it and thirteen others were given real
  analytic derivatives: `LCF`, `DITAN`, `DITHETA`, `DITANF`, `DITHETAF`, `ENPD`, `DM`,
  `EXPD`, `FCF`, `ASTF`, `ENPZ`, `EXPZ`, `MAG` and `ILL`. Each is validated against
  finite differences in its own test.

  This matters beyond the operands named. **One** operand without an analytic derivative
  forces the **whole** merit onto finite differences, so a single monitor row — a row you
  added to watch a number, not to drive the design — was costing exact gradients on every
  other row in the function.

  `ILL` is worth calling out: its derivative now includes the motion of the vignetting
  boundary itself. Measured against independent central differences it is *more* accurate
  than the finite differences it replaces, because the boundary is found by bisection and
  a difference quotient cannot see past that quantisation.

- **Preview could report a compute path the run did not take.** Two gaps. Downgrading the
  *derivative* (analytic to finite-difference) was described as falling back from Native,
  which is untrue when the run is still native — the two are now reported separately. And
  the support rules that depend on the **system** rather than the operand were missing
  entirely: `MAG` is analytic only under an EPD aperture, the `DIT*` family only when the
  field type is not Object Height, `ENPD`/`EXPD` only when the aperture is not
  Object-Space NA. Each of those used to reach the engine and fail.

- **A newly inserted merit row arrived at weight 1 with a target of 0.** For any operand
  carrying a scale — `EFL`, `BFL`, `TTRACK`, `MAG` — a target of 0 is never what anyone
  means; it is the most destructive value available, and at weight 1 the row does not wait
  to be filled in, it immediately demands the quantity go to zero. On a 100 mm design one
  unfilled `EFL` row contributed 99% of the merit's sum of squares, and the optimizer
  traded image quality away chasing it. Deleting that single row took the same design from
  0.0915 to 0.028.

  New rows now arrive at **weight 0**, which the evaluator already treats as a first-class
  state: the residual is skipped while the Value is still computed and displayed. A new row
  therefore reads as a *monitor*, and starts influencing the merit only when you give it a
  weight deliberately.

- **`add_operand` through the MCP interface ignored the surface for the paraxial family.**
  `PL`/`PM`/`PN`/`PX`/`PY`/`PZ` are addressed by a surface index rather than by a surface
  span, and it was never set — so the operand evaluated to 0 against a target of 0, a
  residual of 0, perfectly satisfied, while measuring nothing. A focus constraint authored
  that way does not constrain anything, which is how a coefficient-based merit can look
  healthy while the image plane runs away. The surface is now set, and the paraxial family
  rejects a missing one instead of creating a row that measures nothing.

### Changed

- **There is no longer a limit on the number of surfaces.** The native engine carried an
  internal cap of 256 that was never an optical or a product decision — it was the size of
  a scratch buffer that became a limit on what the software would accept. Worse, for most
  of its life nothing checked it. Every such buffer is now sized from the design's actual
  surface count, and a 299-surface system is exercised by the test suite through the value
  path, the aperture solve and both derivative modes.

## 1.0.154 — 2026-09-01

### Added

- **`PRMSA` — one operand for the whole field and spectrum.** Building a
  coefficient-based image-quality merit meant writing one `PRMS` per field per
  wavelength by hand: nine rows for a 3×3 system, each needing its own fractional field
  height, with weights that did not follow the system when a field or wavelength weight
  changed. `PRMSA` expands into exactly those operands, weighted by the system's own
  field and wavelength weights.

  Nothing is given up against writing them out: same sub-operand count, same residuals,
  same Jacobian rows, same merit. The expansion is wavelength-major, which lets both
  engines hold one coefficient pass across a wavelength's fields — on the native
  analytic Jacobian that is 0.812 → 0.385 ms per evaluation on a 3-wavelength,
  3-field double Gauss. Operands written by hand in field-major order do not get that
  reuse.

  `PRMSA` inherits every limitation of `PRMS`, which the merit-function documentation
  now states in one place: it is computed from the aberration coefficients with no ray
  traced, so it cannot see defocus, cannot see colour, degrades with the truncation of
  the series, and takes no account of any surface's aperture — a beam clipped on axis
  or off it gives the same value as one that passes unobstructed.

### Fixed

- **The finite-difference Jacobian was wrong on any design whose variable sat outside
  its own bounds.**

  Each perturbed system was built by passing every variable through the bound
  transform, and that transform clamps a value that violates its bound to just inside
  it. The base the columns were differenced against had not been through the same step.
  So the clamp moved the variable in every perturbed evaluation and never in the base,
  and that constant offset — divided by a step of order 1e-6 — swamped the derivative
  in **every column**, not only the clamped variable's.

  On a Cooke triplet carrying a thickness of 0.99997 against a declared minimum of 1,
  2757 of 2880 Jacobian entries were wrong, including a sign inversion. Designs whose
  variables all respect their bounds were never affected. **Merit values were correct
  throughout** — the merit is a sum of squares and cannot see a derivative's sign, which
  is why this went unnoticed. It affects optimizers using finite differences, including
  Multistart and the DE seeder.

- **A merit built from aberration-coefficient operands screened against a penalty on the
  GPU.** The Seidel totals, the Buchdahl operands, the paraxial-aperture operands and
  `PRMS`/`PRMSA` have no GPU implementation. The whole-merit GPU kernel did not decline
  them; it returned its failure penalty for each, so such a merit evaluated as roughly
  9,000,000 instead of its real value. GPU-accelerated DE seeding on a coefficient merit
  therefore selected its population against that penalty rather than against the design.
  The GPU path now refuses these merits and stays on the CPU, and Preview says so.

- **Importing a ZEMAX file dropped the aspheric layer of a hybrid asphere.** A moulded
  aspheric layer is written as a model glass — `GLAS ___BLANK` with the index and Abbe
  number inline — which carries an index but no material name. The import pass that sums
  air-only surfaces between the last element and the image identified that last element by
  material name, so the layer counted as air: its aspheric back surface was removed, its
  thickness folded into the surface in front, and the image ended up formed inside the
  layer's glass.

  The result was a silently different lens. Edmund's aspherized achromat 49-658 imported
  with an effective focal length of 20.65 mm against the part's nominal 14 mm; four other
  parts in that family were out by 0.6% to 4.3%. The import now asks whether a surface has
  an index rather than whether it has a name, and the five read 12.0151, 18.0159, 14.0289,
  20.0233 and 3.0004 mm against nominals of 12, 18, 14, 20 and 3.

  Only ZEMAX import is affected, and only for a design whose last element is a model
  glass. The stock-lens catalog ships as `.lhlt` and was never affected.

### Changed

- **Semi-diameter solves trace five pupil-rim rays instead of eight.** The system is
  rotationally symmetric and a field has no sagittal coordinate, so the configuration is
  symmetric about the meridional plane and three of the eight rim rays were recomputing
  heights already in hand. **Solved semi-diameters are unchanged** — this is an identity,
  not a coarser sampling, which matters because a sampling reduction would bias an
  aperture envelope downward and make edge and aperture constraints look satisfied when
  they are not. Merit evaluation on the double Gauss above went 0.1664 → 0.1234 ms.

- **Preview names variables that start outside their own bounds.** Such a variable is
  moved onto the bound before the first evaluation, so the run does not begin from the
  design on screen. Preview now reports each one with its value and the bound it breaks.

- **The native Jacobian no longer re-solves semi-diameters twice.** It ran the managed
  solver over the whole system and then solved again internally on its own copy, for the
  base point and every perturbed column. The duplicate real-ray pass is gone; the value
  path keeps its solve, which is not redundant.

### Documentation

The semi-diameter page describes the real-ray fan correctly (eight rim rays, not six)
and no longer frames the difference between the two Auto solve modes as an edge case:
on an f/3, 14° double Gauss with no aspheres the modes differ by +26% on one surface and
−11% on another. Real ray remains the default and the recommendation.

## 1.0.153 — 2026-08-31

### Fixed

- **Code V export wrote glass names Code V cannot resolve.**

  Code V glass names carry no punctuation: the catalogs' `N-BK7`, `S-FPL51` and `H-ZF52` are
  `NBK7`, `SFPL51` and `HZF52` there. Export stripped the dash only for the Schott N-prefix, so
  every other punctuated name went out in a spelling Code V does not accept — 639 of the 754
  punctuated names among the 1515 glasses shipped in `catalogs/Glass`.

  Underscores were the worse half of it, because Code V reads `_` as the separator in
  `GLASS_CATALOG`: Corning's `HPFS_7980` was written verbatim and read as glass `HPFS` from a
  catalog named `7980`. Punctuation is now stripped in general, for every vendor.

- **Code V import invented punctuation that was never there.** Import assumed any name starting
  with `N` followed by a capital was a de-punctuated Schott N-prefix glass and inserted a dash.
  That is right for `NBK7` and wrong for the 28 Hoya glasses genuinely named `NBF1`, `NBFD10`,
  `NBFD265` and so on, each of which became a name no catalog contains — so the surface lost its
  glass on import.

  No string rule can tell those two cases apart. Import now resolves the name against the loaded
  glass catalogs instead: a name a catalog claims as written is kept, otherwise the entry whose
  punctuation-stripped form matches is used, and a name no catalog claims is passed through
  untouched rather than decorated with a dash. Code V's `GLASS_CATALOG` qualifier is honoured
  where present.

  The GUI, CLI, MCP and API import paths all pass their catalogs to the reader. Importing with no
  catalogs loaded falls back to the old N-prefix assumption, since there is then nothing to
  resolve against.

- **A round trip through Code V could return a different glass**, because the catalog was not
  carried with the name. Export wrote the name alone, and import parsed the catalog off and
  discarded it.

  A bare name does not always identify a glass. `SK16` is in both SCHOTT and SUMITA with the same
  n_d but different dispersion formulas, so it bound to whichever catalog was searched first.
  Stripping punctuation adds collisions of its own: Sumita `P-SK50` and Schott `PSK50` both become
  `PSK50`, so whichever you exported came back as the other.

  Export now writes the catalog in Code V's `GLASS_CATALOG` form — `NBK7_SCHOTT`, `SFPL51_OHARA`,
  `SK16_SUMITA` — and import records the catalogs it bound to on the system, where they become the
  preferred-catalog order for later lookups. A qualifier is written only when the owning catalog is
  one Code V ships: HOYA, OHARA, SCHOTT, CDGM, SUMITA, HIKARI, CORNING. A glass from a catalog Code
  V does not have — MISC, PATENTMODEL, LightPath or your own custom catalogs — is written bare,
  since naming a catalog Code V cannot find would make the material unresolvable there. Our
  `CORNING_B` and `CORNING_FS` are both written as Code V's single `CORNING`, and mapped back on
  import. Where several loaded catalogs answer to one name, the system's catalog preference
  decides; with none set, the name goes out bare.

- **A glass name containing an underscore was split into a name and a catalog.** The MoldStress
  extension writes glasses called `MS_PMMA` and `MS_POLYSTYR`; import took the first underscore as
  the catalog separator and produced a glass `MS` from a catalog `PMMA`. The split now happens only
  when what follows the underscore actually names a catalog.

  Such a name still cannot be exported intact — Code V reads `_` as the separator, so `MS_PMMA` is
  written `MSPMMA`. There is no spelling of that name a `.seq` can carry.

## 1.0.152 — 2026-08-30

### Added

- **Aberration-coefficient merit operands.** A merit function can now be built from aberration
  coefficients and paraxial ray data rather than traced rays. These are closed-form functions of
  the curvatures, thicknesses and indices, so they cost a fraction of a ray-traced evaluation.

  - **Third-order (Seidel)** — `SPHS`…`LCS` over a surface range, `SPHT`…`LCT` for the whole system.
  - **Fifth- and seventh-order (Buchdahl/Rimmer)** — `B5S`/`B5T` through `B7S`/`B7T`, following
    Rimmer (1962). Conic constants and the `A4`, `A6`, `A8` even-asphere coefficients all contribute.
  - **`PRMS`** — an RMS spot estimate assembled from those coefficients, implementing the analytic
    merit function of Robb, *JOSA* **66**, 1037 (1976), referenced to the centroid. Takes a field
    height and a wavelength; `Wave = 0` combines all wavelengths using their weights.
  - **Paraxial ray operands** `PY`, `PZ`, `PL`, `PX`, `PM`, `PN` for marginal-ray height and slope
    at a chosen surface.

  These are a speed choice, not a capability one — the ray-traced operands solve the same problems
  and simply cost more per evaluation.

  Two limits are worth knowing before you use them. Every aberration coefficient is referenced to
  the **paraxial image plane**, so a merit built only from coefficients cannot see defocus: pin the
  image plane with a `PY` operand at the image surface targeted to zero. And each wavelength is
  evaluated at its own focus, so colour does not appear either — `ACT` and `LCT` remain the operands
  that see it. Both are documented in the Merit Function Reference.

- **Preview: which engine will actually run.** Every optimization dialog has a **Preview** button
  beside OK/Cancel. It reports what the run will do before you start it: the merit/Jacobian engine
  it will use, the reason if that differs from what you selected, whether the GPU takes part, and
  the variable and operand counts.

  The dialogs let you choose an engine and a derivative mode, but the optimizer silently overrides
  those for designs it cannot handle, and there was previously no way to see that it had — a run
  could sit on the slower path for a session with no indication. Preview asks the same code the
  optimizer uses to choose, so it cannot disagree with the run.

  Also available as `optimize preview` in the CLI.

### Fixed

- **The semi-diameter derivative used the wrong wavelength's entrance pupil.**

  The semi-diameter solve computes its entrance pupil per wavelength. The analytic derivative
  retraced the ray that set each semi-diameter but launched it from the *primary* wavelength's
  pupil, so for any ray belonging to another wavelength it differentiated a different ray from the
  one that was measured.

  This affected `SD`, `ET`, `EA`, `EG`, `DTRG` and their totals on multi-wavelength designs at
  off-axis fields — measured at up to 22% on individual Jacobian entries. On axis the error
  vanishes, and with a single wavelength it cannot occur.

  The parity suite had been classifying the resulting `EG`/`EA` divergence as an "envelope kink" —
  a genuine non-differentiability — and excluding those rows from its checks. One-sided differences
  showed the forward and backward slopes agreeing with each other everywhere, which means there was
  no kink and the term was simply wrong. Those rows are now checked like any other.

- **Levenberg-Marquardt could fail on merit functions containing `PY`.** The paraxial ray operands
  had no analytic derivative in the native engine. A run requesting native analytic derivatives with
  one of them in the merit function stopped at the first Jacobian instead of falling back. They now
  have analytic derivatives under an EPD aperture, and fall back cleanly otherwise.

- **A converged local optimization reported a failure.** Reaching the damping ceiling with a
  vanishing step means no descent direction exists at any scale — a local minimum, not a failure.
  It now reports convergence. A ceiling reached while steps are still large keeps the failure
  wording, because that is conditioning rather than convergence.

- **Several `OpticalSystem` clones dropped the semi-diameter solve mode and bound handling**, so an
  optimizer working on a clone could use different settings from the design you started with. Every
  clone now goes through one path.

- **Seidel and Buchdahl coefficients on designs with negative field angles.** The coefficients are
  now referenced to the field magnitude, which corrects the sign of the odd-in-field terms
  (`COMAS`, `DISTS`, `LCS` and their totals).

- **The Seidel aspheric term read the `A2` coefficient where `A4` belongs.**

### Changed

- **Basin hopping: a stalled chain can be reseeded from the best design found so far.**
  Basin-hopping chains can now hand a stalled chain the best design another chain has found, rather
  than leaving it to restart itself at random. A chain qualifies only when it has gone **150 hops
  without improving its own best** *and* its best is **worse than 10× the best design found so
  far**. Both conditions are required: a chain that has gone quiet is not necessarily stuck, and
  reseeding on the hop count alone moves every chain onto the leader's design and costs the
  population its diversity.

  Both thresholds are editable in the Basin Hopping and Global Basin Hopping dialogs, and available
  as `elitehops` / `elitefactor` in the CLI and `eliteRestartHops` / `eliteRestartMeritFactor` in
  MCP. Set the hop count to 0 to disable the mechanism.

  The **Stop on no improvement** watchdog now *reseeds* a quiet chain from the best design instead
  of ending it, when there is more than one chain; a single chain still ends the run as before. The
  Basin Hopping dialog's checkbox is relabelled accordingly.

  Every reseed is logged as it happens, with the reason.

- **CLI engine defaults now match the dialogs.** `optimize run`, `multistart`, `basin`,
  `global-basin` and `global` now accept `engine=native|csharp` and `analytic=true|false`, and all
  of them default to **native + analytic**, matching the GUI dialogs. Previously the CLI defaulted
  to C# finite-difference while the dialogs did not, so the same run took a different path depending
  on where it was launched from.

- **`LENSHH_LM_DEBUG=<path>`** writes a per-iteration Levenberg-Marquardt trace for every optimize
  subcommand, including the inner local optimizer of a basin hop.

### Documentation

The Merit Function Reference covers all the new operands, including what `PRMS` cannot see.
Optimization gains sections on Preview and on the reseed thresholds, and the bound-handling guidance
now covers starting from a design with no optical power, where unbounded thicknesses let the
optimizer walk into negative centre thicknesses it does not reliably recover from. The
semi-diameter page describes the two Auto solve modes.

## 1.0.151 — 2026-08-26

### Fixed

- **Edge thickness was measured at the wrong height, and always read too healthy.**
  `ET` / `EA` / `EG` — and the `ETT` / `EAT` / `EGT` totals — take the edge thickness of the gap
  that starts at a surface: the distance from the rim of that surface to the rim of the next. Both
  sags were being evaluated at a single height, the larger of the two semi-diameters, rather than
  each surface at its own rim.

  Where two adjacent semi-diameters differ, that height can fall outside the smaller surface's own
  aperture — the sag is then taken where the surface does not exist, and the result stops being an
  edge thickness at all. The error ran one way: it reported edges as **healthier** than they are.
  On a 47-element conoscope the worst glass edge read 0.99 mm against a true 0.376 mm, so a 62%
  violation of a 1 mm floor was reported as satisfied; where the apertures differ most it read 147
  against 80.

  **Constrained designs may now show edge violations they did not show before.** Those violations
  were always present in the design — the operand simply could not see them. A design you have been
  treating as manufacturable on the strength of a satisfied `EG` or `EA` operand is worth
  re-checking. Designs whose adjacent semi-diameters happen to be equal are unaffected, since the
  two formulas agree there.

  The corrected values are pinned by a reference test carrying independently computed edge
  thicknesses for that design, which the new form reproduces to within 9e-16 and the previous form
  matched at none of them. The existing cross-engine parity suite could never have caught this:
  all four engines computed the same wrong thing, and parity proves only that they agree with each
  other.

  Corrected in all four engines together: managed, native CPU, GPU, and the analytic derivative
  paths. The derivative paths gain something beyond the value: they previously routed the gradient
  through whichever of the pair had the larger semi-diameter, so it jumped discontinuously whenever
  the two crossed. Each surface now carries its own derivative.

- **Merit function editor: the Contribution column was overstated for image-quality operands.**
  Macro operands (`WAVEX`, `SPOT` and relatives) had their residual scaled by the weight instead of
  its square root, and Contribution squares the residual — so the figure shown was a factor of the
  weight too large, ten-fold at the weight of 10 these operands usually carry. Image-quality
  operands therefore looked far more dominant against boundary penalties than they were. **Merit
  values, optimization and every result were unaffected**; only the displayed column was wrong.

## 1.0.150 — 2026-08-24

### Added
- **An alternative local-optimizer step: PSD (pseudo-second-derivative).** Damped least
  squares adds a single damping value to every variable's diagonal term. That one number
  has to stand in for each variable's actual curvature — and in a real lens those curvatures
  differ by many orders of magnitude, so the same damping that steadies a strongly nonlinear
  variable throttles a nearly linear one. It is a classic cause of an optimizer slowing to a
  crawl while still some way from a minimum.

  PSD estimates each variable's curvature directly, for almost nothing, by comparing the
  derivatives from two successive iterations, and uses that in place of the single damping
  value. Two variants are offered: **PSD II** and **PSD III**, the latter being the stronger
  of the two.

  The method is Donald C. Dilworth's, first published in 1978 and refined into the PSD II
  and PSD III variants; the User Guide derives it and cites the original papers.

  Select it with the new **LM Step** control, which appears in every optimizer: Local
  Optimization, Multistart, Basin Hopping, Global Basin Hopping, Global Multi Start,
  Global Evolutionary Optimization, Split Element, Synthesis by SPC, Search Best Asphere
  Surface and Genetic Optimization. In the CLI it is `step=lm|psd2|psd3` on every
  `optimize` subcommand; in the MCP tools it is `stepMethod`. **The default is
  unchanged**, so existing work behaves exactly as before unless you choose otherwise.

  **When it is worth trying.** The benefit grows with the number of variables, because that
  is what widens the spread of curvatures a single damping value cannot cover. On a
  12-variable triplet it changes nothing measurable. On a 21-variable double Gauss it
  reaches minima 5–15% lower. On a 93-variable conoscope the difference is starker: the
  standard step stalled — damping climbing until the steps stopped being useful, giving up
  after 2948 iterations at a merit of 6.25e-2 — where PSD III converged properly at
  iteration 1054 to 6.05e-2, using roughly a third of the work.

  **Where it does not help.** In a full Basin Hopping run on smaller designs it has so far
  performed *worse* than the standard step — reaching poorer minima and having more of its
  hops rejected. It converges quickly to a nearby minimum, which is an asset when refining
  one design and a liability when a search relies on wandering. Treat it as something to try
  on large, stubborn designs rather than as a general replacement, and compare against the
  standard step on your own work before adopting it.

  Selecting PSD switches Broyden Jacobian updates off, because PSD needs two consecutive
  freshly-computed Jacobians to compare. The checkbox updates to show this, and you can turn
  it back on if you want to.

- **Broyden Update is now a visible setting in every optimizer**, alongside LM Step, rather
  than an internal default in most of them. It is `broyden=true|false` on every `optimize`
  subcommand and `useBroydenUpdate` on every optimizer MCP tool. Leave it unset and it
  follows the step method — on for the standard step, off for PSD.

### Fixed
- Three MCP tools (`basin_hopping`, `basin_hopping_start`, `global_basin_hopping_start`)
  applied Broyden updates unconditionally, so choosing a PSD step through the MCP interface
  ran a combination the dialogs would not have chosen. All optimizer tools now leave the
  setting to the step method unless it is passed explicitly.
- `de_pipeline_start` accepted neither `stepMethod` nor `useBroydenUpdate`, though its
  dialog and `optimize deseed` both offered them. It now accepts both.

### Changed
- Synthesis by SPC previously forced Broyden updates on internally. It now follows the
  selected step method, which leaves its behaviour identical under the default and lets PSD
  work correctly when chosen.

## 1.0.149 — 2026-08-23

### Fixed
- **Surface normal on rays that strike a steeply curved surface beyond its equator.**
  The normal of a spherical or conic surface was reconstructed from the sag
  derivative using only the ray's `(x, y)` at the intersection, which always
  produces the normal for the *near*, vertex-side sheet of the surface. On a
  near-hemispherical surface — one whose clear aperture approaches its radius of
  curvature — a steep ray's first intersection can land *past* the equator, on the
  far sheet, where the true normal's axial component has the opposite sign. Such a
  ray refracted in the wrong direction.

  The intersection point itself was always correct; only the normal was wrong, and
  only for rays crossing the equator. In practice that means a handful of rim rays
  at the extreme field of a design with a very deeply curved element: on one
  conoscope the 60° RMS spot read 122 µm where the correct figure is 12.8 µm, with
  visibly divergent rays in the layout, while every other field and every other ray
  was unaffected. Refraction re-orients the normal against the ray direction, which
  hides a pure sign error but cannot repair a wrong-sheet one, so nothing downstream
  caught it.

  The normal is now taken as the gradient of the conic's implicit form, which reads
  the actual intersection point and is therefore correct on both sheets. On ordinary
  rays it is algebraically identical to the previous formula, so designs that never
  put a ray past an equator are unchanged. As a side benefit it removes a numerical
  degeneracy the old form had at the very rim of a steeply curved surface. The fix
  is applied identically in the C#, native, analytic-derivative and GPU engines,
  which are verified against each other on every build.

  Aspheric surfaces keep the previous formulation for now; the same situation is
  possible there but needs a different treatment, since an asphere is not a conic.

### Changed
- **The spot diagram analysis now integrates the pupil the same way the merit
  function does.** `SpotDiagram`'s ring pattern was designed as a *display* layout:
  it placed ring *k* at `rho = k/rings` — the outer edge of each annulus, with the
  last ring exactly on the pupil rim — and then took a plain unweighted average over
  the rays it had drawn. That is a right-endpoint rectangle rule. For a design whose
  aberration climbs steeply toward the pupil edge it over-weights the rim, and the
  reported RMS spot radius came out roughly 15–50% high.

  The RMS and centroid are now computed from a Gauss-Legendre quadrature over the
  pupil (`rho = sqrt(u)`), which is exactly the rule the `SPOT` and `SPOTM` merit
  macros have always used. The analysis and the merit function now agree by
  construction rather than by coincidence.

  **Reported RMS spot radii will decrease** — by around 15–20% on typical designs,
  more where aberration is concentrated at the rim. Nothing about any design has
  changed; the previously reported number was too large.

  **Merit function operands are NOT affected.** `SPOT`, `SPOTM`, `SPOTR` and
  `SPOTMR` — and the wavefront macros alongside them — are untouched: they already
  used this quadrature, which is why they and the spot report disagreed. Optimizer
  results, merit values and saved designs are unchanged, and no design needs
  re-optimizing because of this.

  The geometric (maximum) radius and the drawn spot pattern are also unchanged: the
  pupil rim is still traced, it simply carries no weight in the RMS. The
  rectangular-grid spot mode is unchanged.

### Added
- **A ray-trace parity harness.** The existing comparison fixtures check the
  *wavefront*; a design can match on wavefront and still trace a rim ray wrongly,
  which is precisely what happened above. The new harness compares transverse ray
  aberration ray-for-ray across both principal sections of the pupil, every field
  and every wavelength, and is verified to fail on the defect it guards.

## 1.0.148 — 2026-08-22

### Fixed
- **Wavefront error (`WAVEX`/`OPDX`) on defocused designs.** 1.0.146 corrected the
  exit-pupil wavefront for systems whose exit pupil lies *in front of* the image
  plane, but the correction was applied to every system — including the ordinary
  geometry where the exit pupil lies *behind* the image. On those designs the
  wavefront error was severely under-reported once the design moved away from best
  focus: a conoscope whose real RMS spot was 2.3 mm reported 0.29 waves, where the
  correct figure — the one 1.0.145 reported — is 30.2.

  Because the error only appears away from best focus — exactly where an optimizer
  explores — a `WAVEX`-driven run could be pulled into it and report an excellent
  merit for a design that is badly out of focus. **If you ran an optimization on
  1.0.146 or 1.0.147 and the result looked far better than its spot diagram or
  MTF suggests, re-evaluate it on this release.** Systems at or near focus were
  affected only in the third decimal and need no attention.

  The fix carries the sign of the exit-pupil position through the wavefront
  calculation so the correct form is used on each side of the image plane, in the
  C#, native, analytic and GPU engines alike. Designs with the exit pupil in front
  of the image — the case 1.0.146 addressed — are unchanged.

### Documentation
- Added a wavefront regression guard that needs no external reference data: it
  sweeps the image plane and requires the wavefront minimum to coincide with the
  geometric spot minimum. The existing wavefront comparison fixtures sit at best focus,
  where the two competing formulations agree, which is why this class of error
  could pass them.

## 1.0.147 — 2026-08-21

### Added
- **Reproducible Multistart runs.** Multistart now takes an RNG **Seed**, in the
  Multi Start dialog and from the CLI (`seed=N`) and MCP. It defaults to **1**, so
  a run now repeats exactly by default — which is what lets you change *one*
  setting and attribute the difference to that setting instead of to luck. Change
  the seed (1, 2, 3, …) for a genuinely independent run. Note that runs using the
  **GPU pre-screen** are not yet reproducible: that path still draws its candidates
  from an unseeded generator.
- **Bound handling — Sigmoid or Reflect.** A new system-level setting
  (**System → System Editor → Bound Handling**) chooses how variables with
  `Min`/`Max` bounds are mapped into the optimizer's search space. **Sigmoid**
  (the default, and the historical behaviour) is smooth, but its gradient flattens
  toward zero at a bound, so a variable pushed onto its limit quietly stops
  responding. **Reflect** keeps the variable in physical units and folds
  out-of-range values back inside, giving a constant gradient magnitude and no dead
  zone — usually better on constrained designs, where several variables genuinely
  want to sit against their limits, and on the stochastic searches, whose kicks
  routinely land out of range. The setting applies to every optimizer, is saved in
  `.lhlt`, and is available as `system set-bound-handling` in the CLI and
  `set_bound_handling` in MCP.

  This is *not* the same as the reflective **perturbation** added in 1.0.146. That
  change reflects a random kick back into range before the trial starts; this one
  changes the coordinate mapping the optimizer works in for **every step it takes**,
  including the derivatives it computes. Variables with no bounds are unaffected by
  either mode.

## 1.0.146 — 2026-08-21

### Added
- **Convergence levers in Multistart and Global Multi Start.** Multistart now
  defaults to *reduced-dimensionality perturbation* (a share of trials kick only a
  random subset of variables, reaching adjacent basins a full-variable kick
  overshoots) and *basin memory / diverse restart* (remembers the minima visited and,
  on stalling, restarts far from all of them). With Metropolis acceptance these three
  levers are checkboxes in the Multistart and Global Multi Start dialogs, on by
  default, and can be turned off for the previous kick-and-polish behaviour.
- **Basin-Hopping exploration controls in more places.** The Metropolis walk (and its
  temperature), the restart-at-stall trigger, and the restart jump magnitude are now
  available in Global Basin Hopping and from the CLI and MCP, matching the Basin
  Hopping dialog.

### Changed
- **Continuous vignetting penalty.** The penalty on a design that clips rays is now
  proportional to how many rays are lost and how far they miss, instead of a flat
  wall. A design that drifts into heavy vignetting no longer freezes — Multistart and
  Basin Hopping get a gradient back out toward a vignetting-free solution.
- **Reflective perturbation for constrained variables.** A perturbation that would
  push a bounded variable past its limit now reflects back into range instead of
  pinning to the boundary (a pinned variable stops responding to the search), so
  constrained Multistart and Basin Hopping converge better.
- **Simpler Multistart dialog.** Hooke-Jeeves seeding is now automatic (the manual
  control was removed); low-level LM and engine settings moved to an Advanced
  disclosure.
- **Faster first Basin-Hopping hop** via a parallelized initial refinement.

### Fixed
- **Exit-pupil wavefront for systems with the exit pupil in front of the image**
  (e.g. conoscopes). The wavefront (OPD) map, OPD fan, and RMS wavefront (`WAVEX`)
  operand were collapsing the image-plane defocus term and under-reporting the
  wavefront error; the optical-path difference is now measured along the true ray.
  On-axis results and ordinary systems are unchanged.
- **RMS wavefront on vignetted designs.** The `WAVEX` tilt-removal step is now
  correctly normalized for partially vignetted pupils, which had over-reported the
  wavefront error on designs that clip rays.
- **Relative Illumination analysis on designs brighter off-axis.** When a design's
  off-axis illumination exceeds on-axis (a lower effective F/# off-axis), the analysis
  previously clamped the curve to 1.0 and drew a flat line; it now plots the true
  curve, normalized to the brightest field, so on-axis can read below 1.0 and the
  curve peaks off-axis. (The `ILL` merit operand was already correct.)
- **Stability during parallel glass substitution** across Basin-Hopping chains.

## 1.0.145 — 2026-08-16

### Changed
- **Relative illumination now accounts for the anamorphic off-axis exit pupil.**
  At off-axis fields the exit pupil foreshortens into an ellipse; the previous
  calculation used the entrance-pupil sampling geometry and overstated the
  transmitted solid angle, reporting the illumination falloff as too gradual. It
  now integrates the actual image-space ray-cone footprint. Both the Relative
  Illumination analysis and the `ILL` merit operand use the corrected value and now
  agree; a hand-tuned `ILL` target may need re-checking since `ILL` values shift
  toward the true (lower) off-axis illumination. On-axis is unchanged.
- **Off-axis FFT MTF now diffracts through the anamorphic exit pupil.** Off-axis
  MTF now diffracts the wavefront through the real-ray numerical-aperture footprint
  instead of a circular pupil with a scalar frequency scaling, correcting the
  tangential (previously reported too high) and sagittal response for wide-field and
  off-axis designs. On-axis results, wavefront (OPD) maps, and the FFT PSF are
  unchanged.

## 1.0.144 — 2026-08-13

### Added
- **"Total" (T) boundary merit operands.** A parallel family that sums the bound
  *violation* across every qualifying surface in a range — value = √(Σ per-surface
  hinge²), so every offending surface drives the optimizer, unlike the existing
  worst-case operands (which report only the single worst surface). Full set:
  `CTT/CTAT/CTGT` (center thickness), `ETT/EAT/EGT` (edge thickness),
  `CVT/CVAT/CVGT` (curvature), `SDT` (semi-diameter), `DTRGT` (diameter/thickness
  ratio), `RIT/RET` (chief-ray incidence/exitance angle), and the model-glass
  `NDT/VDT/DPGFT` (Nd/Vd/dPgF over model-index surfaces). The plain operands are
  unchanged, so existing designs reproduce exactly.

### Changed
- **Basin-hopping log now records every per-chain improvement.** In a parallel
  (multi-chain) run the log prints a line whenever *any* chain betters its own best —
  `chain N   RMSE=…   hop …   elapsed` — with a `★ global best` marker on the ones that
  also set a new global best. Previously only global-best improvements were logged.

## 1.0.143 — 2026-08-12

### Added
- **Model glass constraint bulk tool.** A **Model Glass Constraint** button in the
  Variable Editor sets a chosen model-glass parameter (`Nd`, `Vd`, or `dPgF`) as an
  optimization variable — with optional Min/Max bounds — across a surface range in one
  step, applying only to surfaces already in model-index mode. Mirrors the Surface
  Parameter Constraint tool for the fictitious-glass parameters.
- **Multistart run log.** Each Multistart run now writes a per-run improvement log —
  one line per new best (`trial #`, RMSE, wall-clock time) — to a text file under
  `%LOCALAPPDATA%/SynapseOptics/LensHH-LT/logs/`, with the path shown on completion.
  Useful for comparing runs when tuning settings.

### Changed
- **Basin-hopping log is now improvement-driven.** The optimizer log prints one line
  per new global best — `chain`, RMSE, that chain's hop number, and elapsed time since
  the run started — in both the single- and multi-chain runs (GUI) and the CLI,
  replacing the previous per-hop noise. The chain index and per-chain hop are carried on
  the shared progress data so every front-end reports them consistently.

## 1.0.142 — 2026-08-10

### Added
- **ABCD ray-transfer-matrix surface type.** A first-order "black box" surface
  defined by the four elements of a paraxial ray-transfer matrix
  `[x'; ω'] = [[A, B], [C, D]]·[x; ω]`, edited on the surface Properties dialog's
  **ABCD** tab (each element Fixed, Variable, or Pickup). It carries no radius,
  conic, or glass and adds no aberration of its own — a stand-in for a subsystem
  you haven't designed yet, for first-order synthesis. Runs on CPU; phase-based
  analyses (OPD, MTF, Zernike, wavefront) are unavailable while an ABCD surface
  is present.
- **First-order matrix and parameter merit operands.** `A`, `B`, `C`, `D` read
  the paraxial ray-transfer matrix of the sub-system between two surfaces; `DET`
  is its determinant `A·D − B·C` (target `DET = 1` to keep a synthesized matrix
  physically realizable). `PRMV` reads any stored surface parameter. All have C#,
  native, and analytic-derivative support.
- **Seidel aberration merit operands.** `SPHS`, `COMAS`, `ASTGS`, `FCS`, `DISTS`,
  `ACS`, `LCS` — spherical, coma, astigmatism, field curvature, distortion, axial
  color, and lateral color — each summed over a surface range and matching the
  Seidel analysis. C#, native, and analytic-derivative support.
- **Bulk surface-parameter variable tools.** A **Set/Clear Surface Parameter
  Variables** button on the Lens Editor sets or clears a chosen parameter
  (Even Asphere `A2`…`A16`, Paraxial diopters, or ABCD `A/B/C/D`) as a variable
  across a surface range; a **Surface Parameter Constraints** button in the
  Variable Editor does the same with Min/Max bounds in one step.

### Fixed
- **ABCD parameter variables would not persist.** Marking an ABCD `A/B/C/D`
  parameter as a variable could silently revert to Fixed. The parameter editors
  for a surface's non-active families no longer share and clobber the variable
  flags; the setting now sticks.
- **Glass substitution no longer applies to air or non-glass surfaces.** A stale
  "substitute" flag left on a surface that later became an air space (or a mirror
  / non-refractive surface) could cause the optimizer to inject glass into an air
  gap. Glass substitution now applies only to surfaces that currently hold a real
  catalog glass.
- **Stale glass on non-refractive surfaces.** ABCD and Paraxial surfaces are
  index-transparent black boxes; a leftover glass name from a type change is now
  cleared, so it no longer corrupts the index used by neighboring surfaces or
  appears as substitutable glass.
- **2D layout rendering of paraxial surfaces.** In a system containing paraxial
  (ideal thin lens) surfaces, the 2D layout could draw each field's rays crossing
  the paraxial surface at a different axial position, so the ray bundles appeared
  to focus at staggered planes. The rays are now drawn crossing the paraxial
  surface at its true (flat) plane, so the layout renders correctly. Ray tracing,
  optimization, and all analyses were already correct — this was a drawing-only
  issue.

## 1.0.140 — 2026-07-31

### Added
- **Paraxial (ideal thin lens) surface.** A new surface type defined by a single
  parameter — its focal length — that bends rays to a perfect focus with no
  aberration at any ray height. It is useful for first-order layout, for standing
  in for a not-yet-designed group, and as an afocal or relay element. Set a
  surface's **Type** to *Paraxial* in the lens data editor; the focal length is
  entered in **Surface Properties** and can be Fixed, Variable, or a Pickup. When
  it is a variable the optimizer works in optical power (diopters), which stays
  continuous and sign-symmetric through the afocal (infinite-focal-length) case.
  The surface carries the surrounding indices, so it behaves correctly when
  immersed (it focuses at `n·f`). Paraxial surfaces are supported in the GUI, the
  CLI (`surface edit <i> type=paraxial`, `surface variable focal-length <i>`), the
  MCP tools, and the API, and they import and export in the ZEMAX `.zmx` format.
- **Model-glass interchange with the `.zmx` format.** A model glass — a medium
  defined by its index, Abbe number, and partial-dispersion deviation (Nd / Vd /
  dPgF) rather than a catalog name — now imports and exports in the ZEMAX `.zmx`
  format, round-tripping the three parameters. On import, a model glass is also
  matched to the nearest catalog glass for the purpose of the 2D layout shading,
  and the lens data editor shows that nearest-glass name for reference.

### Fixed
- **Front-element vignetting on imported lenses.** A lens imported from a `.zmx`
  file could fail to vignette at a front element — for example a double-Gauss that
  should show a cat's-eye clip would clip on one side only. The clear aperture was
  being overridden by the larger mechanical-edge extent stored in the file, so the
  surface only "clipped" at the mechanical edge (effectively never). Ray clipping
  now uses the clear aperture, so imported lenses vignette the same as when the
  design is built or reopened natively.

## 1.0.139 — 2026-07-30

### Changed
- **GPU image-quality acceleration now covers wavefront and sensitivity operands.**
  The GPU image-quality trace (**Preferences → GPU image evaluation**) previously
  accelerated only spot-based image-quality operands; it now also traces the rays
  for wavefront (`WAVEX`/`WAVEM`/`WAVEC`) and sensitivity (`SENS`) operands on the
  GPU. Global-optimization runs whose merit is built on wavefront error or element
  sensitivity get the same acceleration on a CUDA GPU. Results are bit-identical to
  the CPU path; on-axis-only merits — and machines without a CUDA GPU — continue to
  evaluate on the CPU.

### Added
- **GPU image-quality is now selectable from the CLI and MCP, not only the GUI.**
  `optimize multistart gpuimage` and `optimize basin gpuimage` (CLI), and the
  `useGpuImageQuality` parameter on the Multistart and Basin-Hopping start tools
  (MCP), turn on the GPU image-quality trace — matching the Preferences switch.

## 1.0.138 — 2026-07-29

### Added
- **Automatic vignetting factors.** When a field is vignetted by the system's
  apertures, only part of its pupil reaches the image, and sampling the full nominal
  pupil gives a poor picture of the real image quality — which in turn hurts
  optimization. LensHH-LT can now compute per-field vignetting factors (a pupil
  decenter and compression) automatically, so that spot, wavefront, and other
  image-quality evaluations sample the pupil that actually gets through. Enable
  **Use Automatic Vignetting Factors** in the System settings; the factors are
  recalculated automatically whenever the clear apertures are solved, so they always
  reflect the current design and are never edited by hand. A read-only per-field
  factor table appears in the System Data report, and each analysis carries a
  **Use Vignetting Factors** option.
- **Semi-diameter as an optimization variable.** A Fixed-aperture surface's
  clear-aperture semi-diameter can now be made a variable (**Surface Properties →
  Variable / Pickup**), so the optimizer sizes the aperture directly — trading light
  throughput and vignetting against aberrations — alongside the curvatures,
  thicknesses, and glasses. An automatic on-axis aperture-clearance floor keeps a
  semi-diameter variable from ever being driven below the axial marginal cone, so the
  on-axis beam is never clipped, and automatic vignetting factors keep the merit
  function's pupil sampling correct as the apertures move. See the new
  **Semi-Diameter as an Optimization Variable** guide for a worked example.

### Changed
- **Basin Hopping now escapes stalled searches with full-range restarts.** When
  a hopping chain goes a number of hops without improving, it returns to its best
  design and re-randomizes the shape variables (curvatures, thicknesses, glasses)
  across their full range — a Multistart-magnitude jump — then keeps hopping. This
  gives each chain the global-restart reach that previously only Multistart had, on
  top of Basin Hopping's Hooke-Jeeves and LM refinement, so a multi-chain
  Basin-Hopping run is now competitive with (and often beats) Multistart on the same
  design instead of freezing at the first local minimum. Aperture semi-diameters and
  aspheric coefficients are refined by the LM rather than randomly perturbed, so
  aperture/asphere noise no longer disrupts the shape exploration.
- **GPU acceleration is configured in one place, with a live status indicator.**
  The GPU options that used to appear as per-dialog checkboxes have moved to a single
  **Editors → Preferences** dialog, with separate settings for the image-quality
  trace, the Multistart pre-screen, and the GPU-resident evolutionary population.
  These apply globally to the multi-trial optimizers (Multistart, Basin Hopping,
  Global Search, Differential Evolution); Local Optimization runs on all CPU cores,
  where the GPU doesn't help. Each optimizer dialog now shows a live **⚡ GPU** chip
  driven by ground-truth kernel-launch counters, so you can see which GPU paths are
  actually running *during* a run rather than only after it.

### Fixed
- **The merit-function editor and the optimizers now agree on the initial merit.**
  On a freshly-edited design the merit shown in the editor could differ from the
  starting merit an optimizer reported, because the design was not guaranteed to be
  fully solved (pickups and clear apertures) at the moment the editor evaluated it.
  Both paths now solve the design before evaluating, so the two numbers agree.

### Documentation
- New **Semi-Diameter as an Optimization Variable** guide: what the feature is, how
  to enable it, and a worked Cooke-triplet-with-vignetting example with runnable
  sample files.
- Documented the Basin Hopping full-range restart in the Optimization reference
  (new "Escaping a stalled search" section).

## 1.0.137 — 2026-07-22

### Fixed
- **Optimizers no longer abort on aspheric designs.** A global-optimizer run
  (Basin Hopping or Multistart) or a Local Optimization on a design with aspheric
  surfaces could fail part-way through with an internal "analytic derivative"
  error and **discard all progress**, reverting to the starting design — even
  after the run had improved it considerably. The cause was a *trial* perturbation
  pushing a surface into a geometry where a ray fails to trace; the
  analytic-derivative engine treated that transient, self-correcting trace failure
  as an unsupported operation and aborted the entire run. It now handles such trial
  geometries the same way the rest of the engine does — the offending trial is
  simply rejected, like any other worse trial — so the run continues to completion
  and keeps the improved design.

### Documentation
- Rewrote the **Search Best Asphere Surface** case study end to end: a worked
  three-stage example (spherical → two aspheric surfaces → Basin Hopping with a
  manufacturable glass swap), corrected default settings, an explanation of why the
  search fits the aspheric coefficients rather than the conic constant, and a note
  on widening field sampling before adding aspheric degrees of freedom.
- Corrected the sample-file paths for the **Split Element** and **SPC** case
  studies in the Optimization reference (they now point under `samples/UserGuide/`).

## 1.0.136 — 2026-07-21

### Added
- **Model glass (Nd / Vd / dPgF).** A surface's glass can now be defined by a
  refractive-index *model* — Nd (index at the d-line), Vd (Abbe number), and dPgF
  (relative partial-dispersion deviation) — instead of a named catalog entry.
  Enable it per surface in **Properties → Glass Model**; the three parameters load
  from the current glass, and each can be **Fixed, Variable, or a Pickup**, so the
  optimizer can move continuously through index/dispersion space to discover what
  glass a design *wants*. Disabling snaps the surface to the closest real catalog
  glass. Model glasses are saved in the `.lhlt` file and behave like any other glass
  in ray tracing, analysis, and optimization.

### Changed
- **Better-balanced merit-function normalization.** The global merit function now
  uses a weighted-RMS convention, which rebalances how image-quality, first-order,
  and boundary operands trade off against one another during optimization — designs
  come out more evenly corrected across operand types. **Merit values are on a new
  scale and are not directly comparable to numbers reported by earlier versions.**
- **Safer optimizer defaults.** The default LM iteration and Multistart trial counts
  were raised (LM 6000, Multistart 3000 trials) so a run no longer stops short of
  convergence at the old low caps, and the GUI **Local Optimization** dialog now uses
  the native analytic-derivative engine by default for faster, more accurate steps.

### Fixed
- **High-NA robustness.** A ray that diverged at an aspheric or conic surface could
  leak a non-finite value into the merit function, poisoning an otherwise valid
  optimization. Such intersections are now detected and rejected cleanly, fixing a
  reported failure on a high-object-space-NA design.
- **Afocal image quality.** Corrected the chief-ray piston term in the afocal OPD and
  the centroid/mean-scatter reference for afocal systems, so wavefront and spot
  metrics for riflescopes, telescopes, and other afocal designs are computed correctly.
- **Local Optimizer convergence.** The Broyden-update path could stall short of the
  minimum on a rejected step; it now refreshes the full Jacobian and continues.
  Constrained-variable designs run with the Broyden update off now use the
  finite-difference engine, which evaluates their bounded semi-diameters exactly.
- **Model-index pickup source.** A model parameter (Nd/Vd/dPgF) pickup can only be
  slaved to another model-index surface, so it can never copy a meaningless value
  from a catalog glass.

### Documentation
- New **"Model Glass (Nd / Vd / dPgF)"** section in the Glass Catalogs reference.
  Rebuilt the **Local / Multistart / Basin Hopping** optimization walkthroughs around
  a single Cooke-triplet example with a curated source-of-truth lens-file set —
  showing honestly how a local polish refines a design while global search escapes to
  a much better basin, and demonstrating a design rebuilt from a bare stack of flat
  plates.

## 1.0.135 — 2026-07-18

### Added
- **Object Space NA aperture.** The system aperture can now be specified by its
  object-space numerical aperture (`NA = n·sin u`) instead of an entrance-pupil
  diameter or F-number. This is the natural aperture spec for finite-conjugate work —
  metrology, machine-vision, microscope, and relay optics with the object at a finite
  distance. It applies when the field type is Object Height at a finite conjugate,
  round-trips with ZEMAX (the `OBNA` line), and is available in the GUI System dialog,
  the CLI (`system set-aperture na`), the MCP, and the C# API.
- **Object-space telecentric.** A new System option places the entrance pupil at
  infinity, so the chief ray is parallel to the axis in object space and image
  magnification stays constant with object defocus — as gauging and metrology systems
  require. It is enabled together with the Object Space NA aperture and ray aiming Off,
  round-trips with ZEMAX, and is exposed in the GUI, CLI (`system set-telecentric`),
  MCP, and API. System Data reports the entrance pupil at infinity and computes the
  exit-pupil position, image-space NA, and Seidel sums consistently for this case.
- **Clear aperture as an optimization variable.** A surface's clear aperture can be
  optimized directly — a handle for trading image quality against vignetting and
  relative illumination. On Auto surfaces the **Clear Aperture % (CA %)** can be marked
  variable; on Fixed surfaces the **semi-diameter** can. They are set like any other
  variable (Properties → Variable/Pickup) and bounded in the Variable Editor. The stop
  surface is excluded — its aperture is the system aperture — so its Variable option is
  disabled and the flag is ignored even if a loaded file sets it.

### Changed
- **Rectangular merit grids can now be much denser.** The maximum `GridSize` for the
  `SPOTR` / `SPOTMR` / `WAVEXR` operands is raised from 100 to 256 (matching the
  spot-diagram analysis), and the default analytic-derivative optimizer now evaluates
  dense centroid and wavefront grids that previously fell back to a coarser path —
  useful when an aperture variable needs a smooth vignetting gradient at the pupil edge.

### Fixed
- **Clear Aperture % now actually vignettes on Auto surfaces.** Setting a surface's
  CA % below 100 % previously had no effect on **Auto** surfaces — only surfaces with a
  **Fixed** semi-diameter clipped rays, so the clear-aperture margin was silently
  ignored by the 2D layout, every analysis, and the optimizer. Auto surfaces are now
  clipped at their CA %-scaled semi-diameter, so a CA % below 100 stops the surface down
  as intended: the reduced aperture is drawn in the 2D layout, vignettes rays in the
  analyses (spot diagram, relative illumination, and the rest), and is seen by the merit
  function during optimization. Fixed-semi-diameter surfaces already clipped and are
  unchanged.
- **Seidel coefficients now correct for finite-conjugate Object-Height systems.** The
  Seidel aberration sums used infinite-conjugate marginal- and chief-ray slopes even
  for a finite object distance, skewing the per-surface coefficients (most visibly the
  distortion sum). They now use the correct finite-conjugate object-space slopes, with
  the chief ray crossing the axis at the entrance pupil. Infinite-conjugate systems are
  unaffected.

### Documentation
- New **"Reading the prescription table"** section (the Lens Editor columns —
  Semi-Diameter, CA %, the Fixed SD checkbox — and how Auto/Fixed apertures work) and a
  new **"Aperture variables"** section on vignetting optimization and bounds. Expanded
  and corrected the rectangular-vs-Forbes sampling guidance in the Merit Function
  reference.

## 1.0.134 — 2026-07-10

### Fixed
- **macOS machine fingerprint is now stable across network changes.** On macOS the
  machine fingerprint that validates a license could fall back to the computer's
  hostname when the hardware identifier was momentarily unavailable — for example, when
  the app or the MCP server ran with a restricted environment. Because macOS can change
  the hostname when switching Wi‑Fi, docks, or Ethernet, the fingerprint could change
  across a network reconnect, so a previously validated license stopped validating (first‑order
  analyses then returned zeros while ray tracing kept working). The fingerprint now reads
  the stable hardware identifier directly — using an absolute tool path so it resolves
  even under a restricted environment — and, if that is ever unavailable, falls back to a
  persistent per‑machine identifier instead of the hostname. Windows and Linux are
  unaffected.

  Note: a macOS machine affected by the old behavior may need to re‑activate once after
  updating; the identifier is stable from then on.

## 1.0.133 — 2026-07-09

### Fixed
- **HYLD tolerance-sensitivity (SENS) operand now correct in the C++/GPU engine.**
  For the first optical surface the engine computed the ray direction from a trace
  of the whole system instead of the collimated launch ray, which skewed SENS
  values (the effect is largest near normal incidence, where SENS is most
  sensitive). The C++/GPU result now matches the reference engine exactly. Only
  affects merit functions that use the SENS operand.
- **Front Focal Length now correct for infinite-conjugate systems.** The paraxial
  Front Focal Length traced the angle ray through the object distance; for an object
  at infinity that distance is stored as a large sentinel, which was propagated
  instead of skipped, so FFL was reported as an astronomically large number. It now
  treats the object as infinite and reports the true front focal length. Effective and
  back focal lengths, layouts, spot diagrams, and MTF were unaffected.
- **Total Track now correct for stop-first systems and infinite gaps.** When the first
  surface is the aperture stop, the airspace to the first lens is now **included** when
  it is a real front stop (positive gap) and excluded only when the stop sits behind the
  first surface (negative gap) — previously that gap was always dropped, understating the
  track. An afocal / infinite spacer between elements is also no longer summed into the
  track. The correction is applied consistently everywhere total track is computed —
  the paraxial report, the 2D layout, the TTRACK merit operand, and the optimizer's
  Jacobian — in both the C# and native engines (CPU and GPU), which now share a single
  total-track routine so the value can never diverge between views again.

## 1.0.132 — 2026-07-05

### Fixed
- **Auto element diameters no longer shrink when a later element is capped.** The
  automatic semi-diameter solver sized each element only from rays that reach the
  image, so putting a smaller Fixed aperture on a rear element would make corner
  rays vignette there and — because those rays were then dropped — retroactively
  shrink the *front* Auto elements too. On retrofocus wide-angle designs this made
  the large front negative element too small to admit the full field. The solver
  now sizes each surface to the rays actually incident on it, so a downstream Fixed
  cap only vignettes (as intended) without deflating upstream Auto elements.
  Applied in both the C# and native engines (drawing, analysis, and optimization).
  All-Auto systems are unchanged.

## 1.0.131 — 2026-07-02

### Fixed
- **2D layout now draws the correct beam for F/# apertures.** When a system's
  aperture was specified as an image-space F/number (rather than an entrance-pupil
  diameter), the 2D layout renderer fell back to a hardcoded 5 mm pupil, so the
  drawn ray bundle was a fixed 10 mm-wide pencil that didn't fill the elements or
  the stop — F/#-defined objectives looked nothing like the real design. The
  renderer now converts F/# to the entrance-pupil diameter (EPD = EFL / F#, the
  same conversion the semi-diameter solver and every other analysis use), so the
  drawn rays fill the correctly-sized elements. EPD-specified systems are
  unchanged.
- **FftMtf F/# accuracy.** Three FftMtf paths (image-side numerical aperture used
  for the diffraction-cutoff scaling, and the annular diffraction-limited
  obscuration ratio) used the same 5 mm fallback for F/# apertures; they now use
  the correct EFL/(2·F#) pupil, so MTF cutoffs and obscured-pupil DL curves are
  exact for F/#-defined systems.

## 1.0.130 — 2026-07-02

### Fixed
- **Layout PNGs now honor the surface-0 start.** Saving a 2D system-layout image
  — via the MCP `save_render_png` tool or the CLI `show layout --save` — always
  drew the layout from surface 1, ignoring the object distance, so finite-object
  and afocal-collimator systems could not be exported starting at surface 0 (only
  the live render window respected the setting). `save_render_png` gains a
  `startFromSurface1` parameter (default true) and a `numRays` parameter; the CLI
  `show` command gains `--from-object` and `--num-rays`. The default is unchanged,
  so infinite-conjugate layouts render exactly as before.

## 1.0.129 — 2026-07-01

### Fixed
- **MCP 2D layout: element diameters now size to the full field.** When the MCP
  server rendered a system whose surfaces use Auto semi-diameters, it drew the
  elements at a 5 mm fallback instead of the true beam size, so wide-field designs
  showed lens outlines that were too small (only the on-axis pupil was covered).
  The MCP now solves Auto semi-diameters before rendering (and on load), matching
  the GUI, so element outlines reflect the real aperture across all fields.
  `get_system` reports the solved semi-diameters, and saving persists them.

## 1.0.128 — 2026-06-28

### Added
- **GPU pre-screen tuning knobs.** The Multistart GPU pre-screen gains two
  controls in the Hardware-acceleration strip: **Min change (%)** and
  **Population ×**. *Min change* is a difference gate — only designs that are
  structurally different from the running best (a glass swap, or a refractive
  surface whose curvature moved by more than the set percent) are evaluated, and
  the same threshold keeps the surviving designs distinct from one another.
  *Population ×* multiplies the device-fill candidate count per batch (e.g. 10×
  for a much larger pool). Together they turn the value-only sieve from a refiner
  into a basin-escape tool. The knobs are also available in the **Global Multi
  Start Optimization** dialog (applied to every restart) and via the CLI / MCP /
  .NET API.

### Changed
- **GPU pre-screen survivors are now selected for diversity.** A larger candidate
  pool previously collapsed onto the lowest-merit (least-changed) designs, so a
  bigger population gave the LM polish little to do. Survivors are still ranked by
  merit, but near-duplicates are skipped so the pool spreads across the feasible
  region — a larger population now improves coverage instead of concentrating.
- **GPU pre-screen result telemetry** adds a GPU↔CPU parity figure and a survivor-
  spread readout, so you can confirm at a glance that the sieve scored exactly the
  design the optimizer polishes and how varied the surviving designs are.

### Fixed
- **GPU pre-screen now tracks glass substitutions correctly.** When the search had
  walked to a different glass, the pre-screen could score candidates against the
  original glasses while the LM polish used the current ones — feeding the
  optimizer designs that behaved as if infeasible. The pre-screen now always
  evaluates exactly the design the optimizer reconstructs.

## 1.0.127 — 2026-06-25

### Added
- **Global Basin Hopping (HJ + LM).** A new cooperative, run-until-you-stop
  optimizer (Optimization → "Global Basin Hopping HJ+LM…"). It launches one
  basin-hopping chain per physical core; when a chain stalls (its mandatory
  no-improvement watchdog fires, or it exhausts its hops) it **restarts seeded
  with the best design found by the other chains** and keeps digging, until a
  global time limit elapses or you press Stop. Where Global Multi Start casts the
  widest net, this drills the deepest single answer — all chains pool their best
  basin. On completion the Chains tab is an apply-gallery of each chain's best
  design (apply any one), and a "Save chains to" folder writes every chain's best
  as a separate `.lhlt`. Available in the GUI, the CLI (`optimize global-basin …
  timeout= globalmin= savechains=`), MCP (`global_basin_hopping_start`,
  non-blocking — poll `optimize_status`), and the .NET API
  (`IOptimization.GlobalBasinHopping`).

## 1.0.126 — 2026-06-24

### Added
- **Save every basin-hopping chain.** Parallel basin-hopping can now write each
  chain's final design to its own `.lhlt` file in a folder you choose (best-merit
  first), not just the single global best — so you can compare or post-process all
  the basins a run found. In the Basin-Hopping dialog set the folder with the new
  "Save chains to:" box and "Browse…" button; from the CLI pass
  `optimize basin … savechains=<folder>`; via MCP set `saveChainsFolder`; and the
  .NET API gains `IOptimization.BasinHopping(…, saveChainsFolder)`.
- **Deduplicate a folder of designs (CLI).** New `dedup <inputFolder> <outputFolder>`
  command reads every `.lhlt` in a folder and writes only the structurally-unique
  designs to an output folder (keeping the best-merit representative of each group) —
  handy for collapsing the many near-identical results a chain export produces. Tune
  the match strictness with `digits=N` (default 5 significant figures).

### Changed
- **DE seed output now favors diverse forms.** `optimize deseed` selects the
  polished seeds for diversity (a representative of each distinct lens form, with
  crowding) instead of only the lowest merit, so you get genuinely different
  starting designs; the lowest-merit design is still included. Pass `no-niche` to
  revert to pure lowest-merit selection.

## 1.0.125 — 2026-06-19

### Added
- **Parallel basin-hopping.** Basin-hopping optimization can now run several
  independent chains at once — each a full hop-walk from its own random start — and
  returns the single best design found across all of them. A lone chain leaves most
  cores idle; running one chain per core fills the CPU and explores many basins in
  parallel, reaching markedly better designs for the same per-chain budget. Choose
  the chain count in the Basin-Hopping dialog ("Chains": 0 = automatic, one per
  physical core; 1 = the classic single chain), from the CLI
  (`optimize basin chains=N`), or via the MCP tools (`chains` parameter). Single-chain
  mode is unchanged and still shows the full live per-variable trace.

## 1.0.124 — 2026-06-18

### Fixed
- **Global Evolutionary Optimization seeds are now consistent.** A seed's reported
  merit now matches the merit you see when you re-open the saved design. Previously
  the GPU-resident search could report a different (worse) merit than the saved seed
  actually had, because each candidate was sized against the starting design's clear
  apertures instead of its own.
- **Search seeds no longer have negative thicknesses.** Element and air-gap
  thicknesses are now bounded throughout the evolutionary search by the variable's
  own limits and by any center-thickness merit operands (CT / CTG / CTA), so the
  search stays inside the feasible range on both CPU and GPU.
- **The focus solve respects center-thickness constraints.** The per-member focus
  (back-focal-distance) solve no longer drives the compensator airspace outside its
  CT / CTA limits — the constraint takes precedence, so the solve focuses as well as
  it can within the allowed range instead of, e.g., collapsing a constrained
  back-focus to zero.
- **"Penalize vignetting" is now applied consistently on the GPU.** Off-axis rays
  that miss the aperture are penalized during GPU merit evaluation exactly as on the
  CPU, so a design can no longer look artificially good by clipping off-axis light.
- **Degenerate wavefront rays no longer corrupt the merit.** A ray that fails to
  reach the exit-pupil reference sphere is now treated as a failed (vignetting) ray
  and penalized, instead of producing an undefined (NaN) merit on the CPU or a
  misleadingly clean value on the GPU.

## 1.0.123 — 2026-06-17

### Performance
- **Optimization now runs at full speed in the background (Windows).** Differential
  Evolution, Multistart, and local optimization no longer slow down when LensHH-LT
  loses foreground focus — or when it runs headless via the CLI or the MCP server.
  The app opts out of Windows 11 power throttling (EcoQoS), which otherwise parks
  compute threads on the efficiency cores whenever the window isn't in front.

### Fixed
- **Closing an optimization or synthesis dialog now stops its run.** Previously,
  closing one of these dialogs while a run was in progress left its worker threads
  running until the whole application was exited. Now closing the dialog cancels the
  run, exactly like the Stop button. Affects Local optimization, Multistart,
  Basin-Hopping (HJ+LM), Genetic, Search Best Asphere, Split Element, Synthesis by
  SPC, Global Evolutionary Optimization, and Global Multi Start Optimization.

## 1.0.122 — 2026-06-15

### Global Evolutionary Optimization (new — formerly "DE Starting-Design Pipeline")
- **New "Global Evolutionary Optimization"** — generates a diverse pool of
  starting designs from scratch (even flat parallel plates): a Differential-
  Evolution population search explores glass + form, with a per-member **focus +
  EFL conditioner**, then polishes the best N seeds with **Multistart-LM (default)
  or Local-LM** into a gallery. All pre-polish seeds are saved by default.
- **GPU-resident DE (optional).** With a CUDA device the whole vary→condition→
  evaluate→select loop runs on-device and the population fills the GPU; bit-
  identical to the CPU path otherwise.
- **Reproducible** — the whole run (DE search **and** Multistart polish) reproduces
  from the Base seed (each candidate's polish is seeded `BaseSeed + rank`).
- **Run logs** — each run writes a `de_run_*.log` (settings header + per-candidate
  source / merit-before / merit-after / polish-time) outside the lens-file folders,
  for easy run-to-run comparison.
- **Polish a saved set** — re-polish a folder of previously-saved DE seeds without
  re-running the search.
- Controls: GPU on/off, generations, population, glass-sub %, the focus/EFL
  conditioner (surfaces + EFL-adjust tolerance, default ±5%), polish method/count,
  and the Multistart polish knobs (trials, stop@cap, σ start/cap, LM/trial).
- Available in the GUI, CLI (`optimize deseed`), MCP (`de_pipeline_*`), and C# API.

### Optimization menu
- Renamed **"Global Search" → "Global Multi Start Optimization"** and reordered the
  Optimization menu so the two global modes group below Basin-Hopping HJ+LM.

### Linux
- The Linux native library is now built against **glibc 2.35** (Ubuntu 22.04), so
  it loads on 22.04 and newer (a pre-release `.so` required GLIBC_2.38).

## 1.0.121 — 2026-06-13

### Global Search (new optimization mode)
- **New "Global Search" mode.** Instead of returning a single best design, it
  runs N independent Multistart restarts from your starting point and collects a
  browsable **gallery of structurally-distinct, locally-optimized solutions**.
  Each restart uses a non-overlapping random seed, and results are de-duplicated
  by lens *form* (glass set + element power-sign signature) so the gallery shows
  genuinely different design forms — not near-copies of one. Available in the GUI
  (Global Search dialog), the CLI (`optimize global`), the API, and the MCP server.

### MCP server
- **Long-running operations are now non-blocking.** Multistart, Basin Hopping,
  Split-Element, SPC synthesis, and the new Global Search no longer tie up the MCP
  connection while they run. Each exposes a `*_start` tool that launches the run
  and returns a job id; poll `optimize_status` for progress and the final result.
  The old blocking variants were removed.

### Fixes
- **`add_surface` no longer crashes ray tracing.** Surfaces added with the
  `add_surface` MCP tool stored a *null* material for air surfaces, which raised a
  `NullReferenceException` ("object reference not set") in the ray tracer — while
  `add_singlet`-created surfaces worked. `add_surface` now uses the same empty-air
  convention as the rest of the engine.
- **Engine hardening against null materials.** A surface's material can no longer
  be null (it is coerced to the empty-air convention at the data model), so a null
  from any tool, an older or externally-authored `.lhlt`, or a missing field can't
  crash ray tracing on any platform.

## 1.0.120 — 2026-06-11

### Multistart (global optimization)
- **Reverted the perturbation-sigma schedule to grow-on-rejection.** The
  2026-06-06 "triangle-wave" schedule was a regression: on a rejection it shrank
  sigma *below* its starting value before growing, so the search dug into the
  current basin instead of climbing out and rarely escaped. Sigma now starts
  small and grows on rejection (up to the cap) to escape, resetting to the small
  start only on a new best. The historical default **Init Sigma = 0.001** is
  restored.
- **Fixed a sigma-reset bug.** A Metropolis center move (accepting a worse design
  as the new search center) was resetting sigma to its small start even though it
  isn't an improvement — so when stuck, sigma kept snapping back and never grew
  large enough to escape. Sigma now resets only on a genuine new best.
- **Sigma escalation with patience.** Sigma grows one step only after several
  consecutive batches without a new best, so it climbs toward the cap gradually
  rather than all at once.
- Net effect: substantially more reliable global search — on real designs it now
  finds better solutions, and faster, than before.

### Glass substitution
- **New "Rescale on Glass Swap" option.** When a glass is swapped during
  optimization, the element's curvatures are rescaled by `(n_old−1)/(n_new−1)` so
  its optical power is preserved — keeping the swapped design feasible instead of
  broken, which improves the typical result. **On by default for Multistart**
  (validated to help); **off by default for Basin Hopping** (its small-step
  trajectory is over-perturbed by the curvature jump). No effect when glass
  substitution is off.

### Performance
- **Removed nested-parallelism overhead in Multistart / Basin Hopping.** Those
  modes already run one trial per core; each trial's local optimizer no longer
  also spawns its own parallel Jacobian-column loop on top of that (it does so
  only for a standalone single optimization, which still owns all cores).
  Results are unchanged — the Jacobian and the optimization outcome are
  identical; only wasted thread-scheduling work is removed.

### macOS
- **Fixed the Samples menu**, which previously could not locate the bundled
  samples folder inside the macOS `.app` package.

## 1.0.119 — 2026-06-09

### Linux (GPU)
- **GPU acceleration on Linux.** The Linux build now ships the native CUDA
  kernel (`lenshh_kernel.fatbin`, native SASS for `sm_80/89/90/120`) alongside
  `liblenshh_native.so`, so the GPU value pre-screen engages automatically when
  an NVIDIA device is present — previously the Linux package shipped without the
  kernel and silently ran CPU-only. No CUDA toolkit is required on the target;
  the prebuilt cubin means no first-run JIT. Falls back to CPU when no GPU is
  found.
- Built against Ubuntu 22.04 (glibc 2.34) for broad compatibility — runs on
  22.04 / 24.04+, RHEL 9 / Rocky 9, and common datacenter Linux images.
- Validated on RTX 4060, A100, H100, and RTX PRO 6000 (Blackwell); GPU output
  is bit-identical to the CPU path. See the case study at
  synapseoptics.com/case-studies/.

## 1.0.118 — 2026-06-07

### macOS (Apple Silicon)
- **Official macOS build.** LensHH-LT now ships as a signed `LensHH-LT.app`
  bundle for Apple Silicon (M1 or later) — download, unzip, and double-click.
  Previous releases required building from source on macOS. The package bundles
  the GUI plus the CLI, MCP server, Ollama bridge, and MeritEvalBench, along with
  the full sample-lens set, the stock-lens catalog, the glass catalogs, and the
  documentation. Optimization is CPU-only on macOS (no GPU).
- The build is ad-hoc signed but not yet notarized, so the first launch needs a
  one-time right-click → **Open** (Gatekeeper "unidentified developer"), the
  macOS equivalent of the Windows SmartScreen "Run anyway". Intel Macs are not
  supported — the native engine is arm64-only and cannot run under Rosetta.

### Fixed
- **RenderApp auto-launch on macOS/Linux.** The CLI and MCP server hardcoded the
  Windows `.exe` name when locating the render helper, so headless PNG rendering
  could never start the helper on non-Windows platforms. The name is now resolved
  per platform.

### Documentation
- Getting-started, building, and README updated with macOS (Apple Silicon)
  install instructions, and corrected the Intel-Mac guidance (the arm64 engine
  cannot run through Rosetta 2).

## 1.0.117 — 2026-06-06

### Optimization
- **New perturbation schedule for Multistart optimization.** Sigma now follows a
  triangle wave: it starts at the initial value and returns there on every
  accepted improvement; on rejection it first *shrinks* for finer local
  refinement, and only after bottoming out does it grow back up to the cap to
  escape a stuck basin, then bounces back down. This replaces the previous
  grow-on-every-rejection sawtooth, which tended to wander away from
  near-solution designs instead of refining them. New defaults: initial sigma
  0.0003, cap 0.1 (was 0.0001 / 0.5). Basin Hopping is unchanged. The CLI
  (`optimize multistart`/`split`) and MCP (`optimize_multistart`) parameter
  defaults and help text were updated to match the new schedule.
- **Simplified the GPU pre-screen controls.** Removed the single-precision
  ("float") pre-screen toggle and the separate GPU sigma multiplier from the
  Multistart dialog — the pre-screen always runs in full double precision at the
  same perturbation radius as the CPU path. Behavior is unchanged from the
  recommended defaults; the two extra knobs are simply gone.

### Added
- **MeritEvalBench** — a merit-function timing tool (whole-merit value, residuals
  + Jacobian, and the GPU value kernel), reported per design so CPU and GPU
  compare directly. Ships in the Windows installer (`tools\bench`) and the Linux
  AppImage (`--bench`); on macOS it builds from this public repository alone.
- **GPU pre-screen now fills the device.** The Multistart GPU pre-screen sizes its
  per-batch candidate count to the device's occupancy (read from the CUDA driver,
  not hardcoded) instead of a CPU-thread-count heuristic, so the GPU is used at
  full capacity. New `GpuPreScreenFill` setting (default 1.0 = fill the device).

### Changed / Fixed
- **GPU pre-screen sampling**: each candidate's perturbation is now truncated to
  the same maximum radius the non-GPU path would use, so the device-filling
  candidate count samples that region *densely* rather than fattening the
  Gaussian tails and flinging most candidates too far (where merit can't
  recover). New `GpuPreScreenTruncate` setting (default on).
- **Optimization throughput on the shipped engine**: disabled the obfuscator's
  string-encryption pass, which used a lock-protected runtime cache that
  serialized the C# engine's parallel merit evaluation. The C# parallel path is
  now several times faster; algorithm protection (control-flow obfuscation) is
  unchanged and the engine exposes no secret strings.
- **GPU first launch is now instant.** The GPU merit kernel ships as precompiled
  native code (cubin) for the supported GPU generations instead of being
  just-in-time compiled on first use — the first GPU optimization run no longer
  pauses for minutes while the kernel builds. (A GPU whose generation isn't in the
  shipped set simply uses the CPU path; it never stalls.)
- **Faster GPU merit evaluation**: cut the merit kernel's per-thread memory
  footprint ~26× (down to the actual surface count instead of a fixed cap),
  reducing memory-bandwidth pressure on the bandwidth-bound kernel.

Maintenance release. All 1.0.115 users should update.

### Fixed

- **GPU pre-screen (Beta) reliability**: fixed two device-memory layout bugs in the batched
  merit-value dispatcher that could silently disable GPU pre-screening for the remainder of
  the session on some lens/batch-size combinations (scratch buffer undersized for the
  per-design glass table introduced in 1.0.115, and static-input offsets shifted when the
  batch size changed between launches). Results were never affected — evaluation fell back
  to the CPU path — but the GPU speedup could quietly disappear. Verified bit-equal
  GPU-vs-CPU merit on real designs at batch sizes 256–4096 after the fix.
- **GPU diagnostics**: the engine now records the underlying CUDA driver error code of a
  failed GPU launch (`lenshh_gpu_last_cuda_error`), so support can distinguish
  out-of-memory conditions from driver issues in the field.
- **Release packaging**: the Windows installer and Linux AppImage build scripts now verify
  that the packaged engine binaries were built in the production configuration, and the
  engine binaries bundled with this release have been rebuilt accordingly.

## 1.0.115 — 2026-06-04

**Two unrelated improvements stack to give 1.0.115 the largest end-to-end optimization speedup any LensHH-LT release has shipped.** First, the analytical Jacobian work that landed across Phase 9 ports every operand family that matters in practice — CT/CTA/CTG, CV/CVA/CVG, ET/EA/EG/DTRG (including bounded variants), arithmetic operands, RI / RE angle ops, SENS, Abso (`|x|`) op-code, and OPD in afocal mode (riflescopes / telescopes / beam expanders) — from finite-difference probes to analytic dual chains. On a representative cooke-class lens with full image-quality + boundary merit the Jacobian step drops from **54 ms (FD) to 13 ms (Analytic) — about 4× per LM iteration**. On SENS-bearing merits the per-`(field, pupil, wavelength)` dual-trace cache delivers an **11.2× speedup** on the Jacobian step alone. Second, a CPU oversubscription bug that had been hurting every multi-threaded Optimize() run was fixed: the C# optimizer used to spawn nested parallelism (outer Multistart threads, each spawning per-Jacobian-column workers in the native bridge), which on a 16-thread laptop ran `N_threads × J_columns` workers fighting for the same 16 cores and was catastrophic on a 96-core workstation. `ParallelNativeJacobian` now defaults **OFF** on every optimizer; `ParallelEvaluation` (operand-level parallelism for residual-only calls) defaults **ON** on LocalOptimizer. Measured net effect on the 16-thread reference machine: **1.8× to 5× faster** depending on merit shape; far larger on workstation-class hardware.

C++ native engine reaches functional parity with the C# evaluator for the operand and variable types that LensHH-LT exposes. Adds GUI dropdowns (Multistart and Basin-Hopping dialogs) to choose engine + Jacobian mode per run. New GPU pre-screen (Beta) screens thousands of Multistart candidates per CUDA launch including glass-swap variants, then forwards the top-K to HJ-LM for full polish — about 2× speedup on a consumer 4060; larger speedups expected on A100. Linux AppImage gets a long-overdue stale-native fix that resolved the "license shows OK but EFL/merit values are wrong" symptom on Linux 1.0.114.

### Added — Release-integration work (2026-06-03 / 04)

- **Linux AppImage native stale-bin fix** (`installer/build-linux-appimage.sh`, `engine/linux-x64/liblenshh_native.so`). The April-23 `liblenshh_native.so` checked into `engine/linux-x64/` was being silently bundled by `dotnet publish --self-contained` into every Linux binary (App, CLI, MCP, RenderApp) via `<None CopyToOutputDirectory="PreserveNewest">`. On Linux, .NET resolves `DllImport("lenshh_native")` from `AppContext.BaseDirectory` BEFORE `LD_LIBRARY_PATH`, so the freshly-built `.so` copied into `AppDir/usr/lib/` by the build script was never the one that actually loaded — the stale bundle next to `LensHH.App` won every time. Symptom in 1.0.114 / mid-115 Linux: `IsActivated` correctly returns true (the stale `.so` still implements Ed25519 verify fine), but every gated compute call ran two-month-old code — wrong EFL, wrong entrance pupil, NaN on optimization. Fix: build script Step 2b now does `cp -f "$NATIVE_SO" "$REPO_ROOT/engine/linux-x64/liblenshh_native.so"` BEFORE the `dotnet publish` calls, so the freshly-built native flows into every binary's publish output via the existing `PreserveNewest` references. The `usr/lib/` copy stays as belt-and-suspenders. Refresh of `engine/linux-x64/liblenshh_native.so` (265 KB → 707 KB, April 23 → June 4) lands alongside in the same commit so any developer `dotnet publish` from now produces a working Linux binary. Cross-repo concern: the same trap exists in principle for Windows and macOS builds — they happen to work because Windows uses `lenshh_native.dll` which the obfuscation publish script rebuilds + copies, and macOS isn't shipped yet. Future task: harmonize the publish flow so the engine/<rid>/ slot is never a stale checked-in artifact.
- **GPU pre-screen Beta — GUI + CLI surface** (`MultistartDialogViewModel.cs`, `MultistartDialog.axaml`, `LensHH.CLI`). Adds the user-facing toggle for the G1.C/G2 GPU pre-screen kernel that ports the whole `evaluate_merit` value path as a single `__device__` function. GUI defaults are *C++ Native + Analytic + GPU pre-screen ON* when a CUDA device is detected and the active design uses features the kernel covers (curvature/thickness/conic variables + the GPU-eligible operand set); auto-disables and shows a tagged reason when it doesn't (aspherics, multi-config, ray-aim modes the kernel hasn't grown a branch for yet). Hardware-acceleration strip on the dialog header surfaces the device name + compute capability and the auto-decision so users can audit it. CLI gains `--gpu-prescreen` / `--no-gpu-prescreen` flags; `optimization status` reports the per-run candidate count, batches launched, and surviving glass-swap variants from `MultistartOptimizer`'s pre-screen telemetry. Per-design `material_ids[N]` plumbing in `GpuPreScreen.cs` + `kernel.cu` lets a single batched launch mix continuous candidates (curvature/thickness/conic perturbations off the current center) with glass-swap candidates (each carrying its own materials_ids row). Beta labeling is explicit everywhere — release-notes language, dialog header, CLI flag help — so users know it can be turned off if a result looks off. Mid-115 user feedback ("HUGE speed increase over 114") was captured against a 24-SM 4060; A100 validation deferred to 1.0.116.
- **TTRACK wavelength column hidden** (`MeritFunctionEditorViewModel.cs`). TTRACK (axial track) is wavelength-independent — adding `OperandType.TTRACK` to the `NeedsWave` exclusion list hides the wavelength column from the merit-function editor for any TTRACK row. Trivial UI fix surfaced by user inspection of the 115 RC; harmless before, but now the table doesn't suggest configurability that the operand doesn't have.
- **Optimization chapter: three illustrated flowcharts** (`docs/optimization.md`, `docs/build/diagrams/`, `docs/images/optimization/`). The user guide now ships Mermaid-rendered diagrams of Multistart architecture, per-trial HJ-LM, and the GPU pre-screen pipeline — embedded as PNGs in the markdown and PDF, with `.mmd` sources committed so they can be re-rendered after edits (instructions in `docs/build/diagrams/README.md`). The PDF builder's image CSS in `docs/build/build.js` got a `max-height: 8.5in; object-fit: contain` rule so tall flowcharts shrink-to-fit instead of being clipped across page breaks on Letter-size pages.

### Added — C++ engine coverage (Phase 9h follow-up, 2026-06-01 / 02)

- **Phase 11 Part 1b (task #117) — WAVEX host post-pass rewritten to match C# `RemovePistonAndTiltFromOpdx`** (2026-06-02). Phase 7d's host post-pass at `batched_eval.cpp:1798-1923` summed the tilt-fit LSQ accumulators (sum_z, sum_zpx, sum_zpy) over every raw per-slot residual — counting each (px, py) once per wavelength. The C# canonical algorithm (mirrored faithfully by `merit_function.cpp:1466-1592`) fits the tilt plane on UNIQUE pupil points only, using the wavelength-weighted-average OPD at each unique point. For multi-wave WAVEX merits where OPD varies across wavelengths at the same pupil, the two LSQ fits return different (A, B) tilt coefficients. Phase 11 Part 1b rewrites the post-pass with three matching changes: (1) tilt fit now iterates over unique pupil points within the post-group, computing `avg_v = Σ(w_m·v_m) / Σ(w_m)` and `avg_d[k] = Σ(w_m·d_m[k]) / Σ(w_m)` across all slots at that (px, py), then accumulates the averaged value+derivatives into the LSQ; mirror-doubling for hx-symmetric fields (use_sym from task #112) now applies at the averaged-pupil level; (2) tilt subtraction in its own loop applies (A·px + B·py) to ALL slots in the post-group (matches `merit_function.cpp:1552-1558`); (3) piston removal is now PER-WAVELENGTH for WAVEX (POST_TILT_PISTON) — for each unique wavelength in the post-group, compute weighted mean of post-tilt values and subtract per-wavelength (matches `merit_function.cpp:1561-1592`). WAVEM (POST_PISTON) keeps field-wide piston because its post-groups already key by wavelength. **All 100 BatchedEval / CudaDispatch / family tests still pass**; Probe I 2-field bit-match preserved (single-wave WAVEX in its synthetic system — neither algorithm exercises the multi-wave averaging path so they give identical answers). **Investigation also pin-pointed a separate upstream bug**: Tanabe's "3 × 0.266 µm" wavelengths are actually 0.265985, 0.266, 0.266015 (display rounds), so refractive indices DIFFER per wave. The GPU OPD kernel uses ONLY primary-wave indices (`g_indices` is a single `[num_surfaces]` slab) — produces near-identical OPD per pupil triple. CPU uses each operand's own wave indices (correctly varying). Phase 11 Part 1b post-pass fix is necessary but not sufficient; full Tanabe bit-equality requires task #118 (OPD kernel multi-wave indices, mirrors Phase 7c-2 SPOT plumbing). Until #118 lands, `Phase10Bench --gpu` runs end-to-end but initial merit stays at 8.461 vs CPU 8.437.
- **Phase 11 Part 1 (task #116) — hybrid GPU/CPU operand split restored** (2026-06-02). The architectural intent documented in `project_gpu_cpu_split.md` (2026-05-29) — GPU runs ONLY image-quality operands, CPU OpenMP handles boundary/paraxial/scalar — had drifted: phases 4-10 grew GPU `classify_ops` handlers for EFL/RY/RX/SD/ET/EA/EG/DTRG, and the dispatcher became all-or-nothing. Any unknown operand type caused `rc = -2` rejection, which meant every real production merit (Tanabe has CTA, CTG, TTRACK; every realistic .lhlt has CT-family span operands) bounced through the C# bridge as `NotSupportedException` and never reached the GPU. Phase 11 Part 1 adds: (1) `ClassifiedOp::Family::CPU_HANDLED` enum value as the tag for operands the dispatcher routes to CPU; (2) the classify_ops fall-through `else { return -2; }` becomes `else { fam = CPU_HANDLED }`, and three other reject points — `op.op_code != 0 && != Abso`, ET/EA/EG span (`surface2 != surface1` or `surface1+1 >= num_surfaces`), SD/DTRG out-of-range — also route to CPU_HANDLED instead of returning -2; (3) a `cpu_op_indices[kMaxOps]` array tracks original-array indices for the CPU-handled subset, populated alongside the existing classifier; (4) new scratch slabs `cpu_res_off`, `cpu_jac_off`, `cpu_results_off`, `cpu_count_off`, `cpu_merit_off` sized `num_trials × n_cpu_handled × {1 or 2 or num_variables} × {4 or 8 or sizeof(MeritResult)}` carved out of the existing scratch buffer; (5) per-trial CPU eval injected into the existing OpenMP worker right after `trial_surfs` is built — calls `evaluate_merit_and_jacobian(trial_surfs, …, subset_ops, n_cpu_handled, variables, …)` with the per-trial analytic-scratch slices (`my_operand_duals`, `my_arith_rows`, `my_dasph`, `my_ray_scratch` — same slice formulas as the existing device=0 CPU path); (6) `case ClassifiedOp::CPU_HANDLED:` added to the scatter switch that copies CPU's FINAL residual + Jacobian row directly to `base_residuals` / `jacobian` (bypassing the post-switch op_code/weight/target/bounds processing, which the CPU evaluator already applied); (7) `evaluate_mixed` signature gained `operand_duals_buf` / `arith_rows_buf` / `dasph_buf` / `ray_scratch_buf` defaulted-nullptr params, threaded through from `evaluate_merit_batched`. **Verified**: Phase10Bench `--gpu --lens Tanabe_…_CURVATURE.lhlt --duration 10` now completes end-to-end with `Batched-GPU | Analytic | Broyden=T  …  128 trials × 0.080 s/trial`, classify summary `n_active=241 n_smooth=1 n_opd_groups=9 n_opd_slots=234 n_cpu_handled=6 num_operands=241` — 6 of Tanabe's operands route to CPU (the EA/EG/DTRG spans + TTRACK/CTA/CTG), the rest stay on GPU. All 100 BatchedEval + CudaDispatch + family tests still pass at bit-equal noise floors (Probe I 2-field, FNumber, Phase 8d-3 ObjectHeight, Phase 8d-4 ObjectAngle finite all unchanged — none of them have CPU_HANDLED operands so the new code path is bypassed). **Known follow-up (task #117)**: GPU initial merit on Tanabe reports `8.461E-01` vs CPU's `8.437E-01` — `~0.024` difference on merit ~0.8. The pipeline is wired but the CPU_HANDLED scatter isn't yet producing bit-equal residuals to the single-trial Analytic engine on the full merit. Tracked in #117 with a debug plan. Until that lands, `--gpu` is FUNCTIONAL but not bit-equal on merits with span-CT-family operands. **Phase 11 Part 2 (architectural purification)**: still pending — remove the EFL/RY/RX/SD/ET/EA/EG/DTRG GPU handlers, route all non-image-quality through the Part 1 CPU pass. Shrinks the dispatcher substantially; unnecessary to unblock the GPU timing test (which Part 1 already does).
- **Phase 10b (task #106) — Phase10Bench per-lens info header gains conjugate + expanded-op count + one-line summary** (2026-06-02). The existing `PrintLensInfoHeader` printed surfaces, wavelengths, fields, aperture, ray aiming, afocal, variables, and pre-macro-expansion operand count + op-type breakdown. Phase 10b adds: (1) **Conjugate**: `finite (object distance = X mm)` or `infinite`, determined by `surfaces[0].Thickness` finiteness — critical context for interpreting OPD / ray-aim behavior (Phase 8d/8d-3/8d-4 all branch on this) so it's promoted to a top-level field. (2) **Post-macro-expansion operand count**: appended to the Operands line, so a 8-operand merit that expands to 241 primitive `_WAVEX1`/`_TRCY`/etc. ops makes its real cost visible. (3) **Summary**: a single-line `N=21 W=3 F=3 Aper=EPD Aim=Off Conj=infinite Vars=18 Ops=8/241ex` formatted so a human can grep for it and it copy-pastes cleanly into commit messages or shipped bench tables. The expansion call is wrapped in try/catch so configs that ExpandMacros doesn't yet support don't kill the header. Verified on Tanabe (infinite, EPD): correctly shows `Conjugate: infinite`, `Operands: 8 ... 241 primitive ops post-expansion`, summary line lists all the shape numbers. Pure presentation cleanup; no behavior change on the benchmark cells.
- **Phase 8d-4 (task #113) — OPD GPU kernel adds ObjectAngle finite (Real/Robust) branch + scaffolding for Off+finite ObjectHeight** (2026-06-02). Phase 8d-3 closed ObjectHeight Real/Robust at finite conjugate; #113 extends the kernel's `direction_seed` path to also cover ObjectAngle Real/Robust (the more common case for microscope/lithography optics with finite-conjugate angular fields) and adds the kernel-side direct-construct branch (`off_finite_h_seed`) for Off + finite + ObjectHeight. Kernel diff: three new int params (`off_finite_h_seed`, `field_type`, `const double* g_field_yh[num_groups]`); per-(trial, group) shared cache `s_z1a_v` + `s_dz1a_dvar[W]` computed by thread 0 via `compute_entrance_pupil_position_t<DualT>(dcurv, dthick, g_indices, …) + dthick[0]`; four trace sites (chief stop, chief end, pupil stop, pupil end) extended with a three-way conditional — `off_finite_h_seed` (direct-construct Dual ray from z1a + obj_h + px·R + py·R), `direction_seed + field_type=ObjectAngle` (slot 0/1 on l, m + r.y carries `dya_dvar[k] = -tan(field) · dz1a_dvar[k]` tangents), or the existing Phase 8d-3 ObjectHeight / infinite paths. For `off_finite_h_seed` the implicit-aim invert at the chief and pupil stop sites is skipped (slots 0/1 are zero so det=0 would falsely trigger the failure penalty) — `chief_dlx/dly` and `pup_dlx/pup_dly` zero out; the var chain flows directly through slot 2+k. Dispatcher flags computed from `surfaces[0].thickness` finiteness + `config->ray_aiming == Off` + `config->field_type == ObjectHeight`. Dispatcher: new `d_field_yh[num_groups]` device buffer + HtoD upload + kernel arg; allocation is unconditional (~8 B/group, trivial overhead) so the legacy CudaDispatch direct-kernel probes can pass `field_yh = nullptr` and skip the HtoD without hitting the new branches. Also restructured the chief block to use `if (s_ok) { … }` guards instead of `goto chief_done` so the new Dual<W+2> locals (z1a, r_y, x1a_d, y1a_d, ep_dual) don't violate the C++ "transfer of control bypasses initialization" rule (CUDA/NVCC enforces this strictly for goto past non-trivial constructors). **Validated**: new probe `GpuPathMatchesCpuPath_EflOpd_ObjectAngle_Finite` (ProtoSystem + 500 mm obj_z + 0.5° field + ObjectAngle + Real + 1 EFL + 5 _WAVEC1 × 128 trials × 4 vars) — `|Δr|_max = 2.33e-10` on residuals up to 204, `|ΔJ|_max = 1.16e-10` vs 1e-8 threshold, `|Δmerit|_max = 1.32e-10` on merit ~155 (rel 1.1e-12) — same noise floor as the Phase 8d-3 ObjectHeight test. Phase 8d-3 ObjectHeight probe unchanged at 2.33e-10 / 8.73e-11 / 1.76e-10. All 100 BatchedEval / CudaDispatch / family tests pass; Probe I 2-field still bit-matches; Tanabe 8.437E-01 unchanged. **Carved out**: `GpuPathMatchesCpuPath_EflOpd_ObjectHeight_OffFinite` lives in the file as `DISABLED_` — the kernel-side `off_finite_h_seed` branch is implemented and exercised end-to-end, but the OPD dispatcher's host pre-prep (`batched_eval.cpp` chief failure check) falls through to the legacy `chief_aim = {0,0,1}` + `chief_launch_l/m/n = (0, sin(rad), cos(rad))` default for Off+finite, which doesn't match the kernel's direct-construct path; the host's scalar trace then "fails" and writes the 1e6 FailedGroupPenalty over the kernel's correct result. Filed as task #115 — adding the matching `if (finite_obj && aim_off && is_object_h)` branch in the per-trial worker is ~30-60 min of mechanical work mirroring the existing Real/Robust+finite branch at `batched_eval.cpp:973`. COVERAGE.md "OPD finite-conjugate" row updated to `✓ ObjectHeight Real/Robust (Phase 8d-3) + ObjectAngle Real/Robust (Phase 8d-4); Off + finite + ObjectHeight kernel implemented, host pre-prep tracked as #115`.
- **Phase 7c-2 (task #86) — SPOT-family multi-(hy, wave) groups in the GPU kernel** (2026-06-02). The dispatcher's "first-cut single (hy, wave) group" SPOT restriction (`batched_eval.cpp:404-411`, pre-Phase-7c-2) forced any merit with SPOT operands across multiple fields or wavelengths to fall back to CPU. Phase 7c-2 mirrors the Phase 7c OPD pattern through the SPOT path: classify_ops now tracks `spot_group_hy[kMaxSpotGroups=64]` + `spot_group_wave[]` with per-slot `group_id`; the scratch slabs grow to per-(trial, group) chief_sx/sy and per-(trial, slot) aim_sx/sy; the host pre-prep does per-group chief aim convergence and per-slot pupil aim using each slot's group's launch direction + wave indices; the kernel signature gains `chief_launch_l/m/n[num_groups]`, `group_wave_idx[num_groups]`, `pupil_offset/pupils_per_group[num_groups]`, and a flat `indices[num_wavelengths × num_surfaces]` ptr that each block offsets by its group's wave idx; gridDim becomes `(num_trials, num_groups, 1)` with one block per (trial, group) doing chief work in thread 0 then __syncthreads(). The SpotPupilSlot struct gains a `group_id` field. The output residuals/Jacobian layout stays per-(trial, 2×slot) — only the slot index space widens to cover all groups, so the existing per-operand scatter at `batched_eval.cpp:1887-1909` works unchanged. SPOT-family kind selection (SPOT / SPOTM / SPOTR / SPOTMR) is by-authoring-convention exclusive: SPOT and SPOTR expand to _TRAD/_TRAE → SPOT kernel; SPOTM and SPOTMR expand to _TRCX/_TRCY → RY-batched kernel. The kernel itself only sees _TRAD/_TRAE pairs; centroid removal (SPOTM/SPOTMR) and RMS reduction (SPOTR/SPOTMR) live in the host post-pass on flat per-(trial, slot) output and are unchanged. **Verified**: all 99 BatchedEval + CudaDispatch + family tests pass; Phase 8d-3 ObjectHeight probe and Probe I 2-field still bit-match at noise floor; Tanabe merit 8.437E-01 unchanged. Three direct-kernel test sites in `test_analytic_proto.cpp` (SpotJacobianMatchesHostDual + SpotJacobianMatchesHostDual_N{12,18,30} + SpotJacobianBenchmarkSweep) updated to the new signature (single-group adapter: `launch_l_arr[1]`, `group_wave_idx[1]={0}`, `pupil_offset_arr[1]={0}`, `pupils_per_group[1]={P}`). Bound `kMaxSpotGroups = 64` matches the OPD multi-group cap. Multi-group SPOT validation by extension of `GpuPathMatchesCpuPath_EflSpot` to multi-(hy) and SPOTM/SPOTR/SPOTMR post-pass cross-tests is a follow-up.
- **Task #114 — test-suite analytic-scratch backfill** (2026-06-02). Tasks #107 / #109 / #110 added four caller-allocated buffer params to `evaluate_merit_batched` and `evaluate_merit_and_jacobian` (`operand_duals_buf`, `arith_rows_buf`, `dasph_buf`, `ray_scratch_buf`). All four default to `nullptr` in the header so existing test sites still compile, but Analytic-mode calls return `rc = -2` (or silently produce zero Jacobian on the single-trial path) when the buffers aren't supplied. The test suite had 28 such stale sites in `test_analytic_proto.cpp` plus 5 single-trial call sites in `test_bounded_operand.cpp` / `test_arithmetic_operand.cpp` / `test_ct_boundary_operand.cpp` / `test_conic_variable.cpp` / `test_aspheric_variable.cpp`, all failing as a class. Phase 5.5 #114 adds: (1) a shared `AnalyticScratch{operand_duals, arith_rows, dasph, ray_scratch}` helper at the top of `test_analytic_proto.cpp` sized by `(num_trials, num_surfaces, num_operands)`, used at every batched site; (2) inline `std::vector<double>` allocations at the five external single-trial sites; (3) a one-line addition to the `BatchedEvalMatchesSingleTrial` reference-loop site that uses its own num_trials=1 `AnalyticScratch`; (4) backfill of three pre-existing failures surfaced by the green sweep: `RayTracer.CExportVersion` now accepts both `"0.1.0"` and `"0.1.0+validation-noauth"` (the `LENSHH_DISABLE_ACTIVATION` variant), and `CudaDispatch.OpdJacobianMatchesHostDual` + `OpdJacobianBenchmarkSweep` had `launch_l_arr[1]` / `pup_ll[P]` sized for the pre-Phase-8d-2 per-group/per-slot layout — bumped to per-(trial × group) and per-(trial × slot) replication. **Verified**: all 99 BatchedEval + CudaLoader + CudaDispatch + BoundedOperand + ArithmeticOperand + CtBoundaryOperand + ConicVariable + AsphericVariable + RayTracer tests pass (was: 96/99 immediately post-#114-batched-fix, 16/99 immediately post-#107/#109/#110). Phase 8d-3 ObjectHeight probe and Probe I 2-field remain bit-equal at their respective noise floors. The `AnalyticScratch` helper is now the canonical pattern for any new test that calls `evaluate_merit_batched` in Analytic mode.
- **Phase 5.5 (task #77) — `MultistartOptimizerBatch.BatchSize` auto-tunes from device capability**. The class default has been 200 since Phase 6, which over-provisions a 24-SM GPU (saturates at ~96 trials) and under-provisions a 32+-thread CPU OpenMP worker pool (wants ~96–200 to keep workers fed). Phase 5.5 adds a new native query `lenshh_gpu_query` → `CudaCapabilities` (sm_count, threads_per_sm, max_threads_per_block, warp_size, cc_major/minor) wrapping `cuDeviceGetAttribute` reads on device 0; resulted in `NativeMeritEngine.GetGpuCapabilities()` (lazily cached, returns `Available = 0` when no driver/device) + `NativeMeritEngine.AutoBatchSize(useGpu, maxThreads, …)` which targets `sm_count × 4` on the GPU path and `maxThreads × 3` on the CPU path, rounded up to a 64-trial quantum and clamped to [64, 2048]. `MultistartOptimizerBatch.AutoBatchSize` (default true) makes `Optimize()` call this at run start; `LastEffectiveBatchSize` exposes what actually ran for telemetry. Phase10Bench's `--use-batched` path prints `AutoBatch: N trials/batch  (CLI --batch-size M is the fallback)` per cell. **Verified**: on this 24-SM sm_89 device (RTX-40 class, 1536 threads/SM) the GPU formula gives 96 → rounded to 128; on the same machine's CPU path it gives 16-thread × 3 = 48 → floor 64; Tanabe Multistart-Batch Analytic still converges to 8.437E-01 merit. Phase 8d-3 ObjectHeight, Phase 8c-2 FNumber, and Probe I 2-field all bit-match unchanged. A new gtest `CudaLoader.QueryCapabilitiesPopulatesFields` prints the populated struct as a sanity probe (`sm_89, 24 SMs × 1536 threads/SM = 36864 active, warp 32, blockMax 1024`). The native side defines a POD `LenshhGpuCapabilities` struct (Available, SmCount, ThreadsPerSm, MaxThreadsPerBlock, WarpSize, CCMajor, CCMinor) returned by value; the C# `[StructLayout(Sequential)]` mirror matches. Caller can override via `AutoBatchSize = false` (locks in the user's configured value); the per-occupancy ratio (4 blocks/SM by default) is tunable in `AutoBatchSize(occupancyBlocksPerSm:)` for tests.
- **Phase 8d-3 (task #111) — OPD GPU kernel handles finite-conjugate ObjectHeight Real/Robust**. The `DISABLED_GpuPathMatchesCpuPath_EflOpd_ObjectHeight` probe that Phase 8d-2 filed (1 EFL + 5 `_WAVEC1`, ObjectHeight finite at 500 mm object distance, Real aiming) had a ~447 residual diff and ~8690 Jacobian diff because the GPU `lenshh_opd_jacobian_kernel` was missing two finite-conjugate adaptations the single-trial path already does at `merit_function.cpp:2802`: (1) the implicit-aim seed slots {0, 1} were still on `(xa, ya)` instead of `(la, ma)` — for finite the launch position is the fixed object-plane point `(0, obj_height)` and the var-dependent quantity is the converged direction; (2) `compute_exit_pupil_waves_t` was called with `is_infinite=1` hardcoded, applying the infinite-conjugate input-side projection adjustment that doesn't exist when the input plane is at the object. Phase 8d-3 adds two new int params (`is_finite_opd`, `direction_seed`) to the kernel + dispatcher; when `direction_seed=1` the four trace sites (chief stop, chief end, pupil stop, pupil end) build the Dual ray with `r.x = DualT(launch_x); r.y = DualT(launch_y)` as object-plane constants and `r.l = DualT::seed(ldir, 0); r.m = DualT::seed(mdir, 1); r.n = sqrt(DualT(1.0) - r.l*r.l - r.m*r.m)` as the seeded direction — the implicit-invert math (`J = ∂stop/∂[slot0, slot1]`, solve for tangents) is structurally unchanged; only the slot semantics swap. The two `compute_exit_pupil_waves_t` calls now pass `is_infinite=(is_finite_opd ? 0 : 1)`. The dispatcher in `batched_eval.cpp` computes both flags from the base `surfaces[0].thickness` + `config->field_type` + `config->ray_aiming`; the seed flag stays `0` for ObjectAngle finite and Off-mode + finite ObjectHeight (those need additional Dual chains and stay in scope for a later phase). **Validated**: probe now bit-matches at machine-precision relative noise — `|Δr|_max = 2.33e-10` on residuals up to 204 waves (rel ~1e-12), `|ΔJ|_max = 8.73e-11` (vs 1e-8 threshold, 100× headroom), `|Δmerit|_max = 1.76e-10` on merit ~155 (rel ~1e-12). Tolerance for the residual + merit checks is relative 5e-12 with a 1e-9 absolute floor, mirroring the FP64 noise floor for the extra surfaces[0].thickness=500 mm propagation step the finite-conjugate trace adds. Phase 8c-2 FNumber probe stays at 3.55e-15 / 7.11e-15 (zero mismatches); existing infinite-conjugate OPD test sites updated to pass `/*is_finite_opd*/0, /*direction_seed*/0`. Remaining finite-conjugate OPD GPU gaps: ObjectAngle finite (needs `dya_dvar = -tan(field) · d(z1a)/dvar` chain into `r.y`); Off + finite ObjectHeight (needs `EP_Dual` on the device for direct Dual launch construction). Both filed as task #113.
- **Task #112 — multi-field WAVEX post-pass X-symmetry now keys off `hx`, not `hy`**. Probe I's 2-field configuration (hy=0° on-axis + hy=5° off-axis fields, each with a WAVEX rings=6, arms=12 group) was diverging at residual magnitude ~3.37 / Jacobian ~3.97e-2 between batched-CPU (`useGpu=false`) and the single-trial Analytic reference. Per-op residual dump showed ops 0-5 (the on-axis group, hy=0) bit-matching while ops 6-41 (the off-axis group, hy=5°) all carried a constant offset with CPU values looking "pre tilt+piston removal" and GPU values "post tilt+piston removal" — pointing at the host post-pass in the dispatcher. The merit-function single-trial reference at `merit_function.cpp:1488` gates X-symmetry mirror-doubling by `use_symmetry = std::abs(operands[i].hx) < 1e-10` (mirror-double only when X-field is zero — the geometric symmetry-plane condition); the dispatcher's matching host post-pass at `batched_eval.cpp` was checking `std::abs(opd_post_hy[pg]) < 1e-10` instead — wrong variable. On a 1-field on-axis configuration this happened to agree (both hx and hy were zero); on the Probe I 2-field configuration, the off-axis group had hx=0 (Y-only field) but hy≠0, so the dispatcher disabled mirror-doubling while the single-trial reference kept it on — produced exactly the constant per-op offset the dump showed. Fix: track `opd_post_hx[kMaxOpdGroups]` alongside the existing `opd_post_hy` array, gate post-group matching by hx as well as hy, and key `use_sym` off `opd_post_hx[pg]`. Verified: Probe I 2-field now bit-matches at `|Δresidual| = 1.97e-11`, `|ΔJac| = 4.94e-13`, `|Δloss| = 1.98e-12` (machine-precision noise floor — both losses report identical 3.72979110881); Phase 8c-2 FNumber probe still passes at `|Δresidual| = 3.55e-15` / `|ΔJac| = 7.11e-15` with zero mismatches; Phase10Bench Tanabe `C++ Analytic Broyden=T` unchanged at 176 trials × 11 ms/trial with final merit 8.437E-01. The bug had been latent since Phase 7d's host post-pass landed because Probe D (1-field × 1-wave on real .lhlt) and Probe H were the only cross-tests exercising the multi-group path, and both happened to have hx=0 on all their fields.
- **Phase 4a-validation (task #78) — Probe I added to Phase5LhltValidation as a synthetic-system WAVEX cross-test**. The in-source comments at `test_analytic_proto.cpp:3538` had been calling for "a C# cross-test that calls `MeritFunctionEvaluator.ExpandMacros` on a real WAVEX(rings=6, arms=12) merit and compares useGpu=true vs useGpu=false" — the gtest fixtures up to now used hand-built `_WAVEX1` operands that *might* not match real macro expansion's wire format. Probe I closes that: builds a synthetic 4-surface achromatic-doublet system in-memory (no `.lhlt` file dependency), adds a WAVEX(rings=6, arms=12) macro, calls the **real** `MeritFunctionEvaluator.ExpandMacros` to expand it, then hands the resulting flat operand list to `evaluate_merit_batched(useGpu=false)` and `evaluate_merit_batched(useGpu=true)` and compares residuals + Jacobians + per-trial loss at machine-precision thresholds (`|Δresidual| ≤ 1e-9`, `|ΔJac| ≤ 1e-7`, `|Δloss| ≤ 1e-9`). On the synthetic 1-field configuration: **CPU and GPU bit-match at 1.97e-11 residual / 0.0 Jacobian / 5.66e-12 loss** — confirms ExpandMacros + Phase 4a's `_WAVEX1` kernel + Phase 7d's tilt+piston host post-pass are sound for single-(field, wave)-group WAVEX. Total Phase5LhltValidation failure count drops 18 → 17. The probe's 2-field variant surfaced a separate divergence (~3.37 residual / ~3.97e-2 Jacobian) specific to the multi-group host post-pass on the synthetic system — filed as task #112 with a localization plan because Probe D (1-field × 1-wave on real .lhlt) had been bit-matching too, so this is the first cross-test that actually exercises the multi-group path with the same merit going to both engines.
- **Phase 4c (task #79) — RY kernel gains runtime output-axis flag; RX and `_TRCX` now route through GPU**. Pre-Phase-4c, the RY GPU kernel always read `eres.y` for the output value and Jacobian, so anything that wanted `ray.x` (`RX` operand, or the SPOTM `_TRCX` hidden op whose mirror-symmetry value reduces to raw `ray.x`) fell back to the CPU path via the explicit `batched_eval.cpp:337` `_TRCX` rejection plus a "RX dispatch path is a known pre-existing gap" comment. Phase 4c adds `int output_axis` to both `cuda_run_ry_jacobian` (scalar) and `cuda_run_ry_batched_jacobian` (per-op `const int*` of length `num_ops`, so a single batched launch can carry any mix of RY and RX operands). The kernels pick `eres.y` vs `eres.x` at the scatter site (`kernel.cu` — `const auto& out_comp = (axis == 0) ? eres.y : eres.x;`) — the Dual<W+2> chain is structurally identical in either component, so adding the axis pick is a one-line refactor at the output write. The dispatcher in `cuda_dispatch.cpp` allocates `d_output_axis` (single `int32_t` for the per-op kernel; `num_ops × int32_t` for the batched kernel) and HtoD-copies the per-op array built in `batched_eval.cpp`'s operand-classification loop (`(cls[a_idx].family == ClassifiedOp::RAY_X) ? 1 : 0`). The `_TRCX` rejection at `batched_eval.cpp:337` lifts. Verified: Phase 8c-2 FNumber probe still passes at machine precision (max |ΔJac|=7.11e-15, zero mismatches) — the per-op axis array plumbing doesn't regress the pure-RY ObjectAngle infinite path; Phase10Bench Tanabe `C++ Analytic Broyden=T` runs at 176 trials × 11 ms/trial with final merit 8.437E-01 bit-identical. COVERAGE.md §2g RX row flipped from ✗fb to ✓ for both Batched-CPU and GPU columns.
- **CLI cleanup (task #102) — multi-config orphans removed from the LensHH-LT CLI surface**. Dropped four out-of-scope hint sites that referred to features only the planned LensHH-Pro will expose: the `config=N` parameter on `merit add` (`MeritCommand.cs:564`), the `config=N` parameter on `pickup add` (`PickupCommand.cs:124` plus the `[config=N]` chunk in its inline help block at :17 and the usage error at :91), and the `'system field-variable'` / `'config variable'` references in the `optimize`'s no-variables-defined warning (`OptimizeCommand.cs:727`) and the `variable list` empty-list hint (`VariableCommand.cs:64`). The underlying data-model fields (`ConfigurationNo` on `MeritOperandDesc`, `SourceConfigurationIndex` on the pickup record) stay so a Pro-authored `.lhlt` file with multi-config metadata round-trips through LensHH-LT cleanly — only the CLI surface for setting them at author time is gone. Rationale: per `project_repo_layout` and the COVERAGE.md §7 production-blockers list, **multi-configuration and FieldY variables are explicitly out of scope for LensHH-LT and are planned for LensHH-Pro**; leaving advice that pointed at "use `config variable`" or "use `system field-variable`" was actively misleading because no such subcommand exists in LT.
- **Phase 7e (task #85) — Phase5LhltValidation re-run at N=200 on all 4 .lhlt lenses**. Bumped `const int numTrials = 32` → `200` in all four N=32 probes (B Real, C synth-EFL, E Off, F Robust, plus the synthetic Probe-D 1f×1w) in `Phase5LhltValidation/Program.cs`, rebuilt, and ran against the current native DLL containing the full Phase 6→9 + #95→#110 + #96 cascade landed today. **Result: 17 probes failed at N=200, identical to the 17 that fail at N=32.** Same set, same mismatch magnitudes — Probe D's machine-noise floor scales from 2.34e-11 (N=32) to 4.67e-11 (N=200), which is just a larger pool, not a degradation. Bit-equal cells (Probes C, D, H) stay bit-equal; pre-existing mismatch cells (B, E, F, G) carry the same diffs they had at N=32. The long refactor cascade from this session did not introduce any new validation regression and did not break any previously bit-equal probe. Pre-existing failures (out of #85 scope, all have separate root causes): Probes B/E/F's WAVEX-with-curvature-vars residual mismatch (~1.6–2e3 magnitude on WideAngle-class lenses, same root cause class as task #111's OPD finite-conjugate work); Probe G's FNumber + N=1 mismatch (~1e6 = FailedGroupPenalty triggering on one side; the Phase 8c-2 per-trial fix doesn't help at N=1 because there's no perturbation); Probe F's CPU NotSupportedException on lenses where the underlying config aiming is Robust (the batched-CPU per-trial worker path doesn't yet support Robust + Analytic; single-trial does post-Phase 9).
- **Phase 8d-2 (task #96) — per-(trial, group/slot) `aim_to_stop_finite` plumbing in the OPD GPU dispatcher**. Phase 8d lifted the dispatcher rejection of `FieldType::ObjectHeight` (and finite conjugate via Phase 8e), but the per-trial OPD aim loop was still unconditionally calling `aim_to_stop` (the infinite-conjugate Newton secant) with the chief direction replicated to every slot — silently wrong for finite conjugate where each pupil ray heads from a fixed object point toward its own `(px·R, py·R)` at the stop, and each trial's perturbed EP/EFL yields a different converged direction. Phase 8d-2 detects finite conjugate at the per-trial level (`std::isfinite(trial_surfs[0].thickness)`) and branches: for finite ObjectHeight or finite ObjectAngle, the chief and per-slot aim loops compute initial launch direction via the closed-form `(ld0, md0, nd0)` geometry from `analytic-derivatives-plan.md:150` and refine via `aim_to_stop_finite`; ObjectAngle infinite keeps the existing `aim_to_stop` path unchanged. Six new per-(trial, group/slot) scratch slots carry the converged directions; the dispatcher passes per-trial-major arrays to a kernel signature change in `cuda_run_opd_jacobian` (chief from `[num_groups]` to `[num_trials × num_groups]`, pupil from `[n_opd_slots]` to `[num_trials × n_opd_slots]`); the OPD kernel in `kernel.cu` reads `g_chief_launch_l[trial * num_groups + group]` and `g_pupil_launch_l[trial * n_opd_slots + slot]` at thread entry. `batched_scratch_size` bumped by `3 × kMaxOpdGroupsBound + 3 × num_operands` doubles per trial. Verified: Phase 8c-2 FNumber probe (ObjectAngle infinite + FNumber) continues to pass at machine precision (max |ΔJac|=7.11e-15, zero mismatches), confirming the per-trial direction plumbing didn't regress the working path; Phase10Bench Tanabe Analytic still runs at 176 trials × 11 ms/trial with final merit 8.437E-01 bit-identical. The new `GpuPathMatchesCpuPath_EflOpd_ObjectHeight` probe (1 EFL + 5 `_WAVEC1` operands × 128 trials × ObjectHeight at 500 mm object distance) is filed `DISABLED_` because full bit-equality requires two kernel-side follow-ups beyond Phase 8d-2's plumbing scope: the OPD kernel's reference-sphere construction differs for finite vs infinite (single-trial `evaluate_opd` has its own branching the GPU doesn't mirror — gives ~447 residual diff today), and the launch direction's var-dependence through `z1a = EP + obj_thick` isn't threaded as Duals so Jacobian tangents miss that contribution (~8690 max Jacobian diff). Both tracked as task #111 (Phase 8d-3). The plumbing template that landed here — per-trial scratch slot + per-trial-major kernel signature + per-(trial, slot) HtoD + indexed kernel read — is exactly what subsequent finite-conjugate kernel work will build on.
- **Task #110 — three `RayStateT<DualW>[kMaxSurfaces]` scratch arrays moved off the stack**. Completes the stack-overflow remediation begun by tasks #108 (root-cause analysis) and #109 (dasph move). The three arrays — `sd_per_surf` (SD argmax retrace cache), `sens_per_surf_d` (SENS trace cache), and `per_surf_d` (RI/RE angle path) — were ~244 KB each (`RayStateT<DualW>` = 11 `Dual<10>` fields + a `RayStatus` enum, 122 doubles = 976 bytes × 256 surfaces). Combined ~730 KB on stack per analytic-mode tile iteration. They now live in a single caller-allocated `ray_scratch_buf` carved into 3 contiguous regions, sized `num_surfaces × kRayStateScratchPerSurfaceDoubles(=366)` doubles (~57 KB for Tanabe-class, vs ~730 KB stack before). New header constants `kRayStateDualWDoubles(=122)` and `kRayStateScratchPerSurfaceDoubles(=366)` exposed in `include/lenshh/merit_function.h`. A `static_assert` in `evaluate_merit_jacobian_analytic` confirms `sizeof(RayStateT<DualW>) == kRayStateDualWDoubles * sizeof(double)` so the buffer math stays correct if `RayStateT` fields ever change. Plumbed through the same three-layer pattern as task #109: single-trial `evaluate_merit_and_jacobian` adds `ray_scratch_buf` (defaulted nullptr); batched `evaluate_merit_batched` slices per-trial by `t`; C ABI wrappers in `export.cpp` forward; C# `NativeMeritEngine` allocates `_rayScratchBuf` in `EnsureBuffersForShape` and reuses it across calls. Function stack frame drops from ~828 KB (post-#109) to ~98 KB — **a 87% reduction**. Test-suite stack workaround removed: `tests/CMakeLists.txt` no longer needs `/STACK:8388608`; `lenshh_tests.exe` runs on Windows' default 1 MB thread stack with comfortable headroom. Validated end-to-end: Phase 8c-2 FNumber probe still passes at machine precision (max |ΔJac| = 7.11e-15, zero mismatches); bisect probe (single-trial direct Analytic) runs in 1 ms; Phase10Bench Tanabe `C++ Analytic Broyden=T` runs at 272 trials × 11 ms/trial, final merit 8.437E-01 bit-identical. The four caller-allocated analytic-scratch buffers (`operand_duals_buf`, `arith_rows_buf`, `dasph_buf`, `ray_scratch_buf`) now cover every stack allocation that used to exceed comfortable thread-stack limits; if a future feature introduces a new large scratch array, the pattern to follow is documented in three places: the project_analytic_stack_overflow memory, the comment block on each buffer in `merit_function.h`, and the `EnsureBuffersForShape` allocation block in `NativeMeritEngine.cs`.
- **Task #109 — `dasph` aspheric-tangent scratch moved off the stack**. Follow-up to task #108's stack-overflow root cause analysis. The 176 KB `DualW dasph[kMaxSurfaces=256][kMaxAsphericCoeffs=8]` array inside `evaluate_merit_jacobian_analytic`'s tile loop is now caller-allocated via a new `dasph_buf` parameter, sized `num_surfaces × kMaxAsphericCoeffs × kAnalyticDualWDoubles` doubles (= num_surfaces × 88 doubles, e.g. 21 surfaces × 88 = 14.4 KB for Tanabe-class). New constants `kAnalyticTileWidth` (8) and `kAnalyticDualWDoubles` (11) exposed in `include/lenshh/merit_function.h` so the C# bridge and tests can size buffers without duplicating magic numbers. Plumbed through three API layers: `evaluate_merit_and_jacobian` (single-trial), `evaluate_merit_batched` (CPU OpenMP per-trial worker slices the buffer by `t`), and the C ABI wrapper in `export.cpp`. C# `NativeMeritEngine` allocates `_daspBuf` in `EnsureBuffersForShape` and reuses it across calls like the other analytic scratch buffers; reuse cost is ~14 KB per Tanabe-class instance, negligible. The reinterpret cast pattern (`DualW (*dasph)[kMaxAsphericCoeffs] = reinterpret_cast<DualW(*)[kMaxAsphericCoeffs]>(dasph_buf)`) preserves both the existing `dasph[s][a]` element indexing and `dasph[si]` row-pointer decay used by `trace_ray_t`, so the rest of the analytic function is unchanged. Validated end-to-end: Phase 8c-2 FNumber probe still passes at machine precision (max |ΔJac|=7.1e-15, zero mismatches); minimal-config bisect probe still passes; Phase10Bench Tanabe `C++ Analytic Broyden=T` runs at 272 trials in 3s at 11 ms/trial, final merit 8.437E-01 bit-identical to pre-#109 baseline. Function stack frame drops ~975 KB → ~828 KB, **a real 15% reduction** — but **not enough to lift the `/STACK:8388608` workaround for `lenshh_tests.exe` on its own**, because the remaining locals (`RayStateT<DualW> sd_per_surf[256]` / `sens_per_surf_d[256]` / `per_surf_d[256]` at ~244 KB each, plus `DualW dcurv/dthick/dconic[256]` at ~66 KB combined) still sum past Windows' 1 MB default thread stack under gtest's per-test overhead. Task #110 filed for the same treatment of those three RayStateT arrays. The dasph buffer pattern there is the template.
- **Stack-overflow root cause for the Analytic hang surfaced by the Phase 8c-2 probe** (task #108). When first writing the FNumber bit-equality test, the CPU per-trial Analytic call never returned — the test infrastructure also showed pre-existing GPU-vs-CPU tests failing with rc=-2, and Tanabe-class Analytic through Phase10Bench worked, so the immediate suspect was Phase 6 batched plumbing. Bisecting down to single-trial direct Analytic with 1 EFL operand and 1 trial reproduced the hang at the public-entrypoint print "dispatching to analytic" with the static `evaluate_merit_jacobian_analytic`'s first body statement never executing. Stack-frame audit: the function declares `DualW dasph[kMaxSurfaces=256][kMaxAsphericCoeffs=8]` (147 KB) plus `dcurv/dthick/dconic` (~55 KB) plus `SdArgmax sd_argmax[256]` plus a half-dozen ray-state arrays — total ~200 KB stack frame. lenshh_tests.exe defaulted to Windows' 1 MB thread stack; gtest + the test's own setup consumed enough that the 200 KB function prolog hit the guard page and the OS handler silently spun (no SEH dialog). Mitigated by linking lenshh_tests.exe with `/STACK:8388608` (8 MB reserve) in `tests/CMakeLists.txt`; the FNumber bit-equality test now runs and **proves Phase 8c-2 end-to-end at machine precision**: 128 trials × (1 EFL + 5 RY) × FNumber F#=4 ProtoSystem with 10× the EPD-baseline curvature perturbation, max |ΔResidual| = 3.5e-15, max |ΔJacobian| = 7.1e-15, max |ΔMerit| = 1.8e-15, **zero mismatches across the full ~4,900-entry comparison**. Also kept the minimal-config bisect probe (single-trial Analytic on EFL-only ProtoSystem) as a permanent regression sentinel — runs in 1 ms and catches anyone reverting the stack-fix. Task #109 filed for the proper architectural follow-up: move `dasph` to caller-allocated scratch (matching the Phase 9f-followup `operand_duals_buf` pattern) so the function frame stays bounded regardless of the static caps, removing the test-stack workaround and protecting production .NET callers (also default 1 MB) from silent hangs at the limit.
- **Phase 8c-2 FNumber bit-equality probe + native test-suite signature alignment** — extends `test_analytic_proto.cpp` with a `GpuPathMatchesCpuPath_MixedEflRy_FNumber` test (1 EFL + 5 RY operands, F#=4 ProtoSystem, 10× larger curvature perturbation than the EPD parent so per-trial pupil_radius drift is visible at machine precision). Also brings 12 direct GPU kernel call sites in the same file into compliance with the new `const double* pupil_radii` signatures (uniform-array pattern: `std::vector<double> pupil_radii(kNumTrials, kPupilR)` declared right before each kernel call). `evaluate_merit_and_jacobian` declaration gains defaulted-nullptr for `operand_duals_buf`/`arith_rows_buf` so the half-dozen single-trial test files (test_bounded_operand, test_aspheric_variable, test_conic_variable, test_arithmetic_operand, test_ct_boundary_operand, …) compile against the post-Phase-9f-followup signature without code changes — they'll still fail at runtime if they request Analytic mode without supplying buffers, but the build is unblocked. The new FNumber test is marked `DISABLED_` because it surfaces a pre-existing CPU per-trial Analytic-mode hang on the synthetic ProtoSystem + RY operand config (FD-mode variant runs in 108 ms with residuals matching at 3.5e-15, confirming scaffolding + GPU dispatch + per-trial scratch buffer plumbing all work correctly; the hang is real and needs root-causing before the bit-equality assertions can run). Tanabe-class merits via Phase10Bench `--use-batched` continue to complete cleanly, so the Analytic batched path isn't generically broken — the hang is specific to this synthetic config. Tracked as task #108 for follow-up.
- **Phase 8c-2 per-trial pupil_radius in GPU dispatcher + all 5 kernels** — closes the FNumber bit-equality gap that Phase 8c left open. Phase 8c lifted the FNumber rejection by computing `pupil_radius` once on the base surfaces (a single `compute_pupil_radius(surfaces, ...)` call before the per-trial loop) and reusing that scalar for every trial in the GPU batch; for EPD aperture this is correct (system-independent), but for FNumber's `|EFL|/(2·F#)` the per-trial perturbed-system EFL drifts ~sub-percent under optimization, so every GPU trial saw a slightly wrong launch position — diverging from the CPU per-trial path that computes pupil_radius from each trial's actual perturbed surfaces. Phase 8c-2 makes it per-trial throughout: a `pupil_radii[num_trials]` slot is carved from the GPU dispatcher's scratch and filled inside the host pre-prep loop (`compute_pupil_radius` on `trial_surfs` for FNumber; `base_pupil_radius` for EPD). All 5 GPU kernel signatures (`cuda_run_ry_jacobian`, `_spot_`, `_opd_`, `_ry_batched_`, `_sd_`) change `double pupil_radius` → `const double* pupil_radii`; cuda_dispatch.cpp allocates/HtoD-copies a per-trial device buffer per kernel call; kernel.cu reads `g_pupil_radii[trial_id]` into a local scalar at thread entry, so all existing marginal-trace code (`(0, pupil_radius, 0, 0, 1)` seed) keeps working unchanged. CPU per-trial path smoke (Tanabe Multistart, 5s): 432 trials × 12 ms/trial Analytic Broyden=T, final merit 8.437E-01 bit-identical to pre-Phase-8c-2 — confirms no regression on the CPU half of the API.
- **Phase 6 batched-CPU dispatch** (`MultistartOptimizerBatch` end-to-end). The `evaluate_merit_batched` device=0 path now plumbs per-trial analytic scratch (`operand_duals_buf` + `arith_rows_buf`) through the per-trial worker, so each OpenMP-parallel trial gets its own `Dual<W=8>` scratch slice. Native signature adds two pointer params (defaulted nullptr in the C++ namespace header for backwards compat; explicit non-null in the C-ABI for the C# bridge). C# `NativeMeritEngine.ComputeBatchedResidualsAndJacobian` allocates the buffers per call sized to `numTrials × nOps × 9` doubles + `numTrials × nOps` int32. Also extends Phase 9h.2's Abso (`|x|`) op_code support into the batched dispatcher (`batched_eval.cpp:309` gate + post-switch sign-flip), so curvature-only lenses with bounded thickness operands (CTA/CTG/EA/EG/DTRG → Abso hidden ops via macro expansion) route through batched without rejection. **A/B measured on curvature-only Tanabe** (18 curvatures, 8 ops pre-expansion, 1200 trials Analytic Broyden=T): per-trial CPU at 25 ms/trial vs batched-CPU at 45 ms/trial — final merit bit-identical (8.437E-01) confirming correctness, but per-trial CPU is **~1.8× faster** than batched-CPU on this lens. Lock-step LM (every trial bounded by the slowest-converging in the batch) doesn't amortize on 16-way parallelism — batched only pays off on GPU's 1000-way parallelism. The Phase 6 wiring IS the GPU dispatch plumbing: `useGpu=false` → `useGpu=true` and CUDA kernels take over the same API. Phase10Bench gains `--use-batched` and `--batch-size N` flags; the 6-cell per-trial grid switches to a 2-cell batched-CPU grid (Analytic only). Limitation: `MultistartOptimizerBatch.Optimize()` runs exactly `BatchSize` trials per call and exits — bench `--duration` is ignored, match trial counts via `--batch-size N` for fair A/B.
- **SENS analytic trace caching** (Phase 9f follow-up). The SENS emit branch now caches the Dual ray trace per `(hy, px, py, wave_index)` via an `ensure_sens_trace` lambda — last-key match, mirroring Phase 9e's `retrace_sd_argmax` pattern. The SENS macro emits F×W×P×(N-2) `_SENS1` hidden ops grouped by trace key, with each group sharing the *same* ray and reading a *different* target surface. Without the cache, every `_SENS1` re-traced the same ray (~19× redundant work on Tanabe-class SENS merits, where (N-2)=19 surfaces per group). **Measured on Tanabe + SENS (~12,500 expanded ops)**: C++ Analytic Jacobian mean time drops from 413 ms to 37 ms (an **11.2× speedup**); Analytic is now ~34× faster than C++ FD on this lens (37 ms vs 1,262 ms). Trial throughput: 192 trials/30s with C++ Analytic Broyden=T vs 48 trials/30s with C++ FD — exactly the win the FD-vs-Analytic ratio promises on SENS-bearing merits. All 10 Phase 9 probes still pass; SENS Jacobian is bit-identical to FD at the noise floor (5.4E-09).
- **Analytic operand cap removed; scratch is now caller-allocated.** The previous `kMaxArithOps = 1024` hardcoded limit caused SENS-bearing merits (Tanabe + SENS expands to ~12,500 `_SENS1` hidden ops) to be rejected by the analytic dispatcher with `rc=-2`, forcing FD fallback. The fix matches the existing scratch-buffer pattern: `lenshh_evaluate_merit_and_jacobian` now takes two additional buffer parameters (`operand_duals_buf`, `arith_rows_buf`); the C# `NativeMeritEngine` sizes them to actual `nOps` and reuses across calls. No hardcoded limit, no per-call allocation, scales with the lens. The C++ side never allocates — CLAUDE.md no-heap rule satisfied. All 10 Phase 9 probes still pass; regular Tanabe (no SENS) Analytic Jacobian timing unchanged (Jac mean 13 ms — preserved). On Tanabe + SENS, C++ Analytic now runs at all — though it's not faster than C++ FD on this specific lens because every `_SENS1` operand currently does its own `trace_dual` with no per-`(hy,px,py,wave)` caching. Adding that caching (mirror Phase 9e's `retrace_sd_argmax` pattern) is a focused follow-up that should restore the expected ~4× Analytic-vs-FD ratio on SENS-bearing merits.
- **OPD afocal analytic + value path in C++ single-trial** (Phase 9g) — the second Tier A user-cited production blocker, for riflescopes, telescopes, and beam expanders. Previously `evaluate_opd` at `merit_function.cpp:728` returned false immediately when `config->is_afocal != 0`, forcing the entire merit to FD via C# fallback. Now both the scalar value path and the Dual analytic path compute exit-pupil waves via a tilted plane-wave projection: `waves = 1000 · t1 · n_exit / wl_um` where `t1 = -(chief · displacement) / (ray · chief)`, with infinite-conjugate input correction subtracting the same projection on surface 1 (object-space n=1). Refactor extracted the focal/afocal branch into a single lambda (`compute_exit_waves` for scalar, `compute_exit_waves_d` for Dual), so the focal path is untouched. **Validated end-to-end**: Tanabe with `IsAfocal=true` + injected `_WAVEC1`, residuals bit-identical (0.0E+00), OPD Jacobian row max relative diff = 9.3E-05 (FD truncation noise floor). All Tier A and Tier B user-cited Analytic blockers are now closed.
- **SENS / `_SENS1` analytic Jacobian in C++ single-trial.** The tolerance/sensitivity operand (your stated Tier A priority for production fabrication-error budgeting) now flows through the analytic path instead of forcing a whole-merit fall-back to FD. The Phase 9f emit branch traces a per-operand Dual ray, captures the Dual surface normal and Dual ray direction at the target surface, and computes `HYLD = |n1-n2| · (1 - dot(n, ray)) / 6` as a single Dual chain. `|n1-n2|` is a constant w.r.t. optimization variables (it depends only on wavelength + materials, both fixed during opt) — so the chain is just the Dual dot product, structurally simpler than RI/RE which need a `acos` chain. **Validated end-to-end**: residuals match 0.0E+00 between FD and Analytic; Jacobian row max `|FD - Analytic|` = 5.4E-09 (numerical noise floor for h=1e-6 FD step). This unlocks the SENS macro for analytic optimization — a SENS-bearing merit with many `_SENS1` children now gets the full ~4× Jacobian speedup instead of every Multistart trial cascading to FD.
- **Abso (`|x|`) op_code analytic Jacobian in C++ single-trial.** The most common scalar transform users wrap merit operands in — `|EFL - target|`, `|MAG|`, `|distance|`, etc. — now flows through the analytic path instead of forcing the whole merit to FD. Implemented via post-emit sign-flip (multiply Jacobian row by ±1 based on raw operand value) at the main loop and arithmetic Pass B. Restricted to families that populate `operand_duals[i]` with the raw scalar (smooth, sd-dep, arith, CT/CV boundary, RI/RE angle, TTRACK) — ray-trace operands still reject Abso, a documented limitation. Other op_codes (Sin/Cos/Sqrt/Asin/Acos/Tan/Atn) still fall back to FD. **Also fixes a pre-existing latent bug**: the Phase 9a bounded gate compared the raw value (not the op-code-transformed value) to the operand's bounds — invisible previously because op_code was rejected outright; surfaces now. **Validated end-to-end**: `RunAbsoOpCodeParityProbe` injects `|CV|` with a min bound that forces argmin → negative raw → sign-flip path; Jacobian row negation matches FD at 2.2E-11.
- **RI / RE analytic Jacobian in C++ single-trial.** Angle-of-incidence and angle-of-emergence operands (the bedrock of glass-safety constraints — total internal reflection, AR-coating angle limits, etc.) now flow through the analytic path instead of forcing the whole merit to fall back to FD. New emit branch traces a per-operand Dual ray, computes `acos(|n·d|) × 180/π` through a Dual chain with edge-case clamping (`|n·d|>1`, `1-x²` near zero), and selects argmin/argmax surface with the same bound-violation logic as `evaluate_angle_boundary` — argmax-default to match the value path. **Validated end-to-end**: `RunRiAnalyticParityProbe` injects an off-axis RI operand into Tanabe's merit and confirms the RI row's Jacobian matches the FD reference at 5.9E-08 (FD truncation noise floor for h=1e-6); residuals are bit-identical.
- **CV / CVA / CVG analytic Jacobian in C++ single-trial.** Curvature-boundary operands now flow through the analytic path instead of forcing a whole-merit fall-back to FD. Direct mirror of the Phase 9e CT/CTA/CTG pattern with `dcurv[chosen]` substituted for `dthick[chosen]`; argmin/argmax bound-selection logic identical to evaluate_boundary. **End-to-end parity validated**: a new `RunCvAnalyticParityProbe` injects a max-bounded CV operand into Tanabe's merit, compares FD vs Analytic — residuals match perfectly (0.0E+00) and the CV row's Jacobian matches at 4.9E-11 (FD numerical noise floor). Remaining Tier B Analytic gaps from the COVERAGE audit (`op_code` scalar transforms, RI/RE angle-of-incidence) still fall back to FD; staged as follow-up phases.
- **COVERAGE.md stale TTRACK row corrected** — Phase 9e shipped TTRACK analytic at `merit_function.cpp:3100` but the matrix still showed ✗ FD; now reads ✓.

### Added — C++ engine coverage

- **Bounded operands (min/max)** in C++ single-trial AND batched paths. Piecewise residual + tangent-gated Jacobian matching the C# evaluator's `MeritFunctionEvaluator.cs:240-243` semantics bit-exact. (Phase 9a)
- **Conic variables** in C++ single-trial. The existing `dconic[]` Dual array now gets its seed branch; ray-trace operands chain through conic tangents automatically. (Phase 9b)
- **Aspheric coefficient variables + templated aspheric intersection** in C++ single-trial. New `intersect_even_asphere_t` Newton + implicit-differentiation solver, with `even_asphere_sag_t` and `even_asphere_normal_t` helpers in `raytrace_diff.h`. Also fixes a pre-existing latent bug where aspheric surfaces were silently traced as conics in the analytic Jacobian path. (Phase 9c)
- **Arithmetic operands** (`MULTC`, `SUM`, `SUMR`, `DIFF`, `MULT`, `DIV`, `DEV`, `QSUMR`) in C++ single-trial analytic Jacobian. Value-path was already complete; analytic adds per-tile operand-Dual storage + chain-rule Pass B. (Phase 9d)

### Added — GUI

- **DEV engine + derivative selector** in the Multistart and Basin-Hopping dialogs. Lets the user pick C# vs C++ (Native) and FD vs Analytic per run. Defaults to the existing C# + FD behavior of 1.0.114.

### Fixed — Multistart

- **HJ pre-step no longer dominates first-batch wall time.** Previously every Multistart trial ran Hooke-Jeeves before LM with a 50-outer-step default; on a 36-variable design that's ~3,650 merit evals **before LM even starts**, ~76 sec/trial on Tanabe. New `MultistartSettings.HjOnGlassSwapOnly` (default true) confines HJ to glass-swap trials — the only case the algorithm comment cites it as helpful (crossing the post-swap index discontinuity). Continuous-variable trials skip HJ entirely; LM's Marquardt damping handles smooth perturbations on its own. Default `HjStepsPerTrial` also dropped from 50 → 10 for the glass-swap path. Basin-Hopping unchanged (HJ is core to that algorithm, not a pre-step).
- **C++ Analytic now actually runs in Multistart trials.** The native DLL bundled in the prior 1.0.115 build was compiled before the Phase 9e/9e-2 analytic Jacobian source landed, so every "C++ Analytic" trial silently threw `NotSupportedException` and was swallowed by Multistart's per-trial catch. On Tanabe (36 vars, WAVEX + bounded ops) Analytic now runs at ~28k logical evals/sec with Broyden off — about 3.5× the C++ FD rate, matching the expected 1-vs-37 perturbation ratio. Fresh `lenshh_native.dll` is bundled here.
- **Multistart's per-trial catch now logs the first failure.** Previously `catch { /* trial failed, skip */ }` made any per-trial exception (NotSupported, NaN, etc.) silently disappear, so a fully-broken cell looked like "few evals, no error." First failing trial per `Optimize()` call now writes its `GetType().Name + Message + StackTrace` to stderr; subsequent trials in the same run stay silent to avoid spam. Surfaced the Analytic gap above in seconds when a longer benchmark wouldn't have.
- **`NativeMeritEngine` now caches marshaled buffers across calls and reuses a single `MeritFunctionEvaluator` for macro expansion** (Phase 9-bridge perf). Previously each `ComputeResidualsAndJacobian` and `GetResiduals` call allocated ~12 fresh native-layout arrays (`NativeSurfaceData[]`, `MeritOperandDesc[]`, indices, scratch buffers, jac) and built a fresh expander, ~50 KB per Jacobian on Tanabe-class designs. Now buffers are sized on first use, reused across iterations, and refreshed only when the system shape changes. Measured ~35% improvement in LM iter-rate on Tanabe C++ Analytic / Broyden=F (794 → 1,072 iters/sec). Parity verified: Phase 9e probe RMS 0.843715 bit-identical to pre-refactor.
- **C++ Release build now uses `/arch:AVX2 /Ob3 /GL /LTCG`** (or `-O3 -march=native` on Clang/GCC). The Dual<W=8> arithmetic in the analytic Jacobian path is 8-wide vector work that benefits from AVX2's 256-bit registers; aggressive inlining + LTCG let the templated `trace_ray_t<T>` instantiations cross-inline across compilation units. `/fp:fast` NOT enabled — kernel.cu validation depends on strict IEEE fp64.
- **Counter fix for Analytic Jacobian credits.** `LocalOptimizer.ComputeJacobian` was unconditionally crediting `nVars + 1` evaluations to the counter for any native call. For FD that's correct (one base + one per perturbed column). For Analytic it over-credited by ~37× — Analytic is a single forward-mode Dual-chain pass, not 37 perturbed traces. Effect on the bench: Broyden=false looked artificially 2× faster than Broyden=true because each Broyden=false iteration accrued 38 to the counter vs ~1 for Broyden=true. With the fix, the bench correctly shows Broyden=true running ~4-5× more LM iters/sec than Broyden=false on Analytic — matching the algorithm intuition.
- **`ParallelEvaluation` default flipped from false to TRUE on `LocalOptimizer`.** LM does ~1 Jacobian call + 3-5 residual-only calls (base, trial, refresh) per iteration. The Jacobian path has its own parallelism (Knob A in C# / Knob C in C++); flipping this on parallelises the *residual-only* calls too, which dominate per-iter wall time in Analytic mode (where Jacobian = 1 eval) and contribute meaningfully in FD mode. No nesting risk because (a) `ComputeJacobian`'s C# column workers explicitly disable it inside their cloned evaluators, and (b) outer-loop callers (Multistart trials, Genetic LM batch, Asphere candidate search) now explicitly set it back to false to avoid double-saturating the pool. Standalone LM ("Optimize" button, Basin-Hopping inner LM) gets the speedup; outer-parallel uses are unaffected.
- **`ParallelNativeJacobian` default flipped from true to FALSE on every optimizer (Multistart, BasinHopping, Local, Genetic).** The previous default nested two parallelisms — Multistart's Parallel.For at the trial level **and** OpenMP across the Jacobian's columns inside each trial — so on a 16-thread laptop the optimizer was creating 16 × 16 = 256 threads contending for 16 cores. A/B measurement on Tanabe shows the old default cost 1.8-5.0× across all six Engine × Derivative × Broyden cells (worst: C++ FD Broyden=F went from 1,884 to 9,316 evals/sec — a 4.95× regression). On a 96-core machine the same trap would create 9,216 threads on 96 cores. Set the property to `true` explicitly when running a single big Jacobian without an outer parallel loop.

### Documentation

- New `LensHH-LT-NativeCore/docs/COVERAGE.md` — single-page reference matrix showing what C#, C++ single-trial, C++ batched, and GPU each support across operands, variable types, configurations, and modifiers. Cited at file:line throughout. Updated at the end of every C++ or GPU phase.

### Known limitations (unchanged from 1.0.114)

- C++ batched API (`MultistartOptimizerBatch`) still doesn't accept boundary operand types (CT/CV/CTA/CTG) or Thickness variables — Tanabe-class designs still run through C# for Multistart Batch. Tracked for a follow-up release.
- OPD afocal (riflescopes, telescopes) still falls back to C++ FD in the analytic path. Operand value is correct; switch the Derivative dropdown to FD if you see a NotSupportedException on an afocal lens.
- Multi-configuration (zoom systems) and FieldY variables remain out of scope for LensHH-LT; planned for LensHH-Pro.

## 1.0.114 — 2026-05-22

This entry describes the additions accumulated since the initial
1.0.114 release on 2026-05-17. The version number is unchanged (per
the project's "version bump only on release" convention); all changes
below are in the current `LensHH-LT-Setup-1.0.114.exe` installer.

### Added — merit-function surface sentinels

`Surface1` and `Surface2` on every boundary operand
(`CT` / `CTA` / `CTG`, `ET` / `EA` / `EG`, `CV` / `CVA` / `CVG`,
`SD`, `DTRG`) and every angle operand (`RI`, `RE`) now accept
negative-integer sentinels that resolve dynamically at evaluation
time. These survive surface insert/remove/split-substitution
operations that shift absolute indices.

| Sentinel | Resolves to |
|---:|---|
| `0` | Mirror of the other endpoint |
| `-1` | Surface immediately before IMG (`Count − 2`) |
| `-2` | Image surface (`Count − 1`) |
| `-3` | First surface after stop (`StopIndex + 1`) |
| `-4` | Stop surface (`StopIndex`) |
| **`-5`** | **Surface immediately after OBJ (`1`) — NEW** |

These are position sentinels — they always resolve to the indexed
positions above regardless of material. For a clean design (OBJ → L1
→ … → Ln → IMG) `-5` and `-1` correspond to the first and last
refractive surfaces; for designs that include dummy air surfaces at
position 1 or before IMG, they resolve to the dummy. A material-aware
"true refractive" sentinel is planned for a future release. See
`docs/merit-function.md` § *Surface sentinel values* for the full
reference with worked examples.

### Added — `PenalizeVignetting` system flag

`OpticalSystem.PenalizeVignetting` (GUI: System Properties dialog;
MCP: `set_penalize_vignetting`) is a system-wide boolean. When `true`,
the engine forces every failed ray (on-axis OR off-axis) to receive
the stiff per-ray penalty, overriding the default "off-axis vignetting
is tolerated as a deliberate design choice" behavior. **Recommended on
for stock-lens designs** whose lens diameters are catalog-fixed —
without it the optimizer can buy aberration relief by quietly clipping
the off-axis pupil. See `docs/merit-function.md` § *PenalizeVignetting*.

### Added — Stock-lens design pipeline (MCP)

A new family of MCP tools encapsulates a Sasian-style "free-optimize
then stock-substitute" workflow end-to-end:

- **`build_skeleton`** — one-call seed of a `single-single-single`
  (Cooke triplet) lens stack with a real physical aperture stop in a
  selectable air gap. `stopPosition` parameter: `0` leading, `1`
  between L1 and L2, **`2` between L2 and L3 (default, classic Cooke
  position)**, `3` BFL gap. Marks every curvature, glass thickness,
  and air thickness variable, enables glass substitution against the
  chosen catalog, and rewrites template span operands' `Surface1` from
  `-3` to `-5` so the merit covers every refractive surface regardless
  of where the stop sits.
- **`add_singlet`** — insert a complete singlet (front + back surface)
  with every variable / SemiDiameter / Material invariant set
  correctly. Replaces the 12-call ritual of `add_surface ×N` +
  `edit_surface` + `set_variable` + `set_glass_substitution`.
- **`find_matching_stock`** — ranked candidate search across the
  stock-lens catalog for a target (EFL, Ø, glass index). Patterns:
  `single`, `split_pcx`, `split_pcc`, `split_pcx_pcc` (Sasian-style
  positive-negative plano-to-plano).
- **`replace_element`** — surgical element swap. Removes the chosen
  element's surfaces and splices in stock part(s), including
  multi-part patterns (split pairs, doublets, etc.). Reconnects air
  gaps and updates merit-function references.
- **`relocate_stop_scan`** — convert a buried-pupil design
  (`S1.Thickness < 0`) into one with a physically realizable stop by
  scanning every internal air gap and reporting where the entrance
  pupil lands.
- **`set_stock_glass_substitution`** — enable BH glass substitution on
  every spherical glass surface in the current system using the
  `StockGlassesUV` catalog for systems with `min(wavelengths) < 0.380
  µm` and `StockGlassesVisible` otherwise. Aspheric surfaces skipped.
- **`sasian_design_start` / `_status` / `_cancel` / `_discard`** —
  end-to-end orchestrator: skeleton + free-opt + per-element
  substitution + final all-stock save. Returns a job id; runs in the
  background. Documented in `docs/sasian-design.md` (recipe overview,
  every parameter, Phase 1 vs Phase 2 doublet-retrofit flow, pattern
  + candidate-ranking internals, worked F/2.8 example).

### Added — Stock-lens-derived glass catalogs

Two new filtered AGF catalogs ship in
`catalogs/FilteredGlassCatalogues/`:

- **`StockGlassesVisible.AGF`** — 19 distinct glasses harvested from
  every non-aspheric singlet in the stock-lens catalog (Edmund,
  Thorlabs, Ross Optical). N-BK7 dominates; the rest are Schott
  N-SF11, N-SF5, N-SF8, N-LASF9, N-LASF44, LASFN30, N-BAF10, N-BAK1,
  N-F2, N-SK11, B270, CDGM BAF2, Acrylic, and the Corning HPFS_7980
  fused-silica aliases.
- **`StockGlassesUV.AGF`** — 2 base glasses + aliases: CaF₂ and Corning
  HPFS 7980 fused silica (with `C79-80`, `F_SILICA`, `FUSED`, `SILICA`,
  `FUSED_SILICA` all duplicating the HPFS coefficients).

A regeneration script `catalogs/scripts/Build-StockGlassesVisible.ps1`
rebuilds the visible catalog from the SQLite stock-lens index.

### Added — `sasian_design` orchestrator options

- **`bhNoImprovementSeconds`** (default 600 s) — Basin-Hopping
  watchdog. Each BH phase terminates if best merit hasn't improved
  within this many seconds. The timer resets on every best-merit
  improvement. Setting `bhMaxHops` high (2000) and trusting the
  watchdog as the practical termination criterion. Pass `0` to disable.
- **`monochromaticPhase1`** (default `false`) — opt-in. At pipeline
  start the non-primary wavelength weights are zeroed; the optimizer
  minimizes a d-line-only merit during shape + glass exploration. The
  original weights are restored before the final all-stock save so the
  saved file remains valid for downstream polychromatic work.
- **`startFromCurrentSystem`** (default `false`) — Phase 2 entry. Skip
  `LoadTemplate` / `BuildSkeleton` / free-opt and drop straight into
  the per-element substitution loop on whatever system the caller has
  arranged in the session. Intended for doublet-retrofit workflows:
  load a Phase 1 all-stock design, swap one positive singlet for a
  candidate doublet via `replace_element`, manually unlock one
  neighbor (`set_curvature_variables` + `set_thickness_variables` +
  `set_glass_substitution`), then call `sasian_design_start` with the
  flag to re-substitute the unlocked neighbor with a stock part.

### Changed — Optimizer defaults

- `sasian_design` now uses **Basin Hopping + LM throughout** (was LM
  Multistart). BH's auto-detect respects per-surface variable flags so
  locked stock parts (curvatures + glass thickness fixed) are
  automatically skipped from glass substitution; free-opt skeleton
  elements (variables set by `build_skeleton`) stay eligible.
- BH `LmIterationsPerHop` default raised from `60` to **`4000`** in
  the sasian_design surface — matching the GUI BasinHoppingHjLm dialog
  preset. LM still terminates earlier on tolerance for easy
  sub-problems; the higher cap prevents premature exit on harder ones.
- `build_skeleton` default `stopPosition` changed from `1` (between L1
  and L2) to **`2`** (between L2 and L3) — canonical Cooke-triplet
  position; gives near-symmetry around the negative middle element
  and naturally balances coma and lateral color.

### Fixed — Engine: `SurfaceIndexUpdater` invalidation collision

When a surface was removed, a positive `Surface1` / `Surface2` that
pointed at the deleted surface was being replaced with `-1` to flag
the reference as invalidated. But `-1` is also the documented sentinel
for "last refractive surface," so the invalidation silently aliased to
a valid-looking sentinel — span operands lost their actual coverage
and became degenerate. The optimizer would then violate the original
constraint without registering a residual.

Fix: invalidation now uses `int.MinValue` as an unambiguous marker.
`OnSurfaceRemoved` handles it explicitly per kind — span endpoints
snap to `removedIndex` (the surface that took the slot continues the
boundary role), per-surface refs become inert (`0`), pickups are
dropped.

### Fixed — `sasian_design` element-targeting after split substitutions

The substitution loop used a positional `for elem = 1..N` counter
where `N` was the initial skeleton element count. A `split_pcx` /
`split_pcc` / `split_pcx_pcc` substitution at E1 turns the design from
N elements into N+1, so the next iteration's "element 2" targeted the
split partner E1 just inserted (a stock part) instead of the original
L2. The original L3 was never reached; its variable flags stayed set
from `build_skeleton` and BH+LM was free to morph its geometry into
something that didn't match any real stock part. The saved "all-stock"
file's labels then disagreed with its actual geometry.

Fix: the substitution loop now finds the next unsubstituted element
each iteration by scanning for the next contiguous-glass block whose
front surface has `CurvatureVariable=true`. That flag is precisely the
"is this still a free-opt skeleton element?" marker — `build_skeleton`
sets it on every skeleton element; `replace_element` inserts stock
parts with the flag clear. The flag survives across surface
renumbering caused by split inserts.

### Fixed — `relocate_stop_scan`: preserve glass substitutions

The helper used a private `CloneSurface` loop that did not copy
`OpticalSystem.GlassSubstitutions` (which lives on the system, not on
individual surfaces). Saved candidate files therefore came out with
glass-substitution disabled on every glass surface, which silently
defeated any follow-on Multistart that was expected to swap glasses.
Fix: `BuildBaseSystemWithoutDummyStop` and `CloneSystem` now both copy
`GlassSubstitutions` with `SurfaceIndex` re-mapped for the dummy-drop
and stop-insert.

### Fixed — `evaluate_merit` display: residuals for boundary operands

The MCP `evaluate_merit` tool was recomputing the displayed `Residual`
column with the formula `op.IsTargetActive ? (Value-Target)*Weight :
0` — so every boundary operand (`CTA`, `EA`, `CTG`, `EG`, …) reported
residual = 0 in the diagnostic table even when its value was outside
the configured `Min` / `Max` bounds. The actual merit value at the top
of the table was correct (the optimizer saw the real penalty); only
the per-row display was wrong. Fix: use `op.Residual` directly (which
the evaluator computed correctly for both target-mode and bound-mode
operands).

### Installer — stock-lens catalog now bundled

Previously the Windows installer and Linux AppImage shipped only the
glass AGF tree; users had to clone the repo (or copy `catalogs/`
manually) to use any stock-lens MCP tool. Now both installers ship:

- **`catalogs/stock-lens-catalog.sqlite`** — the index that
  `find_matching_stock`, `search_stock_lenses`, `insert_stock_lens`,
  `replace_element`, and `sasian_design`'s stock-substitution phase
  query at runtime (~7 MB).
- **`catalogs/Lenses/<vendor>/.../<part>.lhlt`** — the 7,623 per-lens
  prescription files referenced by the SQLite (~26 MB). Build-time
  `.zmx` / `.zar` / `.seq` / `.xlsx` originals are excluded.
- **`MISC.AGF`** (already bundled, but worth calling out) — picked up
  automatically by the existing `Glass\*.AGF` glob; provides the
  Corning HPFS 7980 fused-silica aliases (`C79-80`, `F_SILICA`,
  `FUSED`, `SILICA`, `FUSED_SILICA`) that stock-lens prescriptions
  reference. Built from public sources only — no OpticStudio MISC.AGF
  content.
- **`StockGlassesUV.AGF`** + **`StockGlassesVisible.AGF`** — also
  already bundled via the existing `FilteredGlassCatalogues\*` glob,
  but called out here because the stock-lens pipeline depends on them
  for auto glass-substitution.

`LensHH.Mcp.StockLensCatalog.ResolveDbPath` finds the SQLite at
`{app}\catalogs\` automatically; the Linux AppRun additionally
exports `LENSHH_CATALOGS_DIR` so the resolver doesn't need to walk
the directory tree.

Installer size impact: **~+10 MB** after LZMA2 ultra64 compression
(~33 MB raw before compression).

### Fixed — Engine: `RayTracer` infinite-conjugate threshold

`RayTracer.cs` line 134 only treated `double.PositiveInfinity` /
`NaN` as "infinite thickness" when deciding whether to skip ray
propagation. Large-but-finite sentinels commonly used as "infinity"
in optical CAD (1e10, 1e18, 1e20 — emitted by OpTaliX, Code V,
legacy ZMX, and the GUI's own infinity convention) were treated as
finite and the trace literally propagated rays through 10^18 mm.
For any off-axis field, `ray.Y` at surface 1 became astronomical
(`tan(14°) × 1e18 ≈ 2.5 × 10^17 mm`). Downstream `SystemLayout`
then auto-scaled the viewport to ~5 × 10^17 mm and the lens stack
rendered microscopic / invisible. Threshold now matches the
existing convention used elsewhere in the engine:
`Math.Abs(thickness) >= 1e10`. Engine commit `2985898`.

### Fixed — Engine: SPC `IsSurfaceCovered` uses post-insertion system

`SpcSynthesisService.AddOrExtendBoundaryOperand` was passing
`_system` (the service-level original parent system) to
`IsSurfaceCovered`, but `surfaceIndex` referred to the
post-insertion `sys` clone. The sentinel resolver consequently
computed `Count-2` against the *pre-insertion* count, missing the
newly-inserted surfaces, and SPC added redundant per-surface
`CTA(N, N)` / `EA(N, N)` operands on top of an existing
`CTA(-5, -1)` / `EA(-5, -1)` sentinel span. Fixed by threading the
branch's `sys` through `AddCenterThicknessOperands` /
`AddEdgeThicknessOperands` / `AddOrExtendBoundaryOperand`. Engine
commit `684304b`.

### Fixed — GUI: merit-function editor accepts the `-5` sentinel

`MeritFunctionEditorViewModel.cs` had hard-coded `minV = -4` on
`Surface1` / `Surface2` input validation. When the user typed `-5`
in the merit-function grid the setter silently rejected the input
and the cell reverted to whatever the underlying value was —
producing the appearance that "the GUI rewrote -5 to 1." The
engine has supported the `-5` sentinel since `3e1e5c9`; the GUI
input was the lone holdout. Now accepts the full `-5..-1` range.
LT commit `2c43406`.

### Fixed — GUI: `Basin-Hopping HJ+LM` dialog checkbox/label overlap

The "Stop on no improvement" `CheckBox` had `Grid.ColumnSpan="5"`
(covering columns 0-4), but the "Timeout (s):" `TextBlock` next to
it lives in column 4 — the two overlapped pixel-by-pixel and
rendered as the garbled string `Stop on no improvememendut (s):`.
Reduced ColumnSpan to 4 so the checkbox stops cleanly before
column 4. LT commit `5dc760f`.

### Fixed — Installer: `build-installer.bat` line endings

`build-installer.bat` was checked in with LF-only line endings.
`cmd.exe` tolerates LF most of the time but occasionally misreads
the file character-by-character — in particular when invoked via
PowerShell's `& "...bat"` or even `cmd /c`. Symptom: leading
characters of `setlocal` / `cd /d` get eaten (e.g. `'tlocal' is
not recognized`), so `cd /d "%~dp0\.."` silently fails, the
subsequent `dotnet build -c Release` runs from PowerShell's cwd
(often the engine repo), picks up `LensHH-LT-Engine.sln` instead
of `LensHH-LT.sln`, and bombs trying to compile engine `Tests/`
projects. Converted to CRLF; script content unchanged. LT commit
`52f404c`.

### Build & deploy

- LT installer rebuilt via `installer/LensHH-LT.iss`. Filename
  remains `LensHH-LT-Setup-1.0.114.exe`.
