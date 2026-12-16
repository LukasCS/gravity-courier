  {
    slug: 'gravity-courier',
    row: 48,
    skill: 'Unity',
    name: 'Gravity Courier',
    tagline: 'A puzzle platformer where you flip gravity to carry parcels past spikes.',
    summary: [
      'A Unity 6 project written by hand: the rules live in an engine-free assembly in whole-number maths, and the game, editor build script and tests sit in their own assemblies. Sprites and sounds are made in code.',
      'A route finder searches the real rule code and proves all six levels can be finished. The web page replays a recorded run of those routes, labelled as a recording; the Unity WebGL build is not run yet.',
    ],
    kinds: ['game'],
    stack: ['Unity 6', 'C#', 'NUnit', '.NET 8', 'JavaScript'],
    live: { url: 'https://lukascs.github.io/gravity-courier/', label: 'Watch the recorded run', embed: true },
    checks: ['9 of 9 checks in one command: 28 of 28 rule tests, all 6 levels solved with 0 deaths, the recording matches a fresh run step for step.', 'Route finder: 231,003 states in 816 ms for all six levels. Unity build and browser test not run yet.'],
    shots: [
      { file: 'gravity-courier-1', alt: 'The courier carries a parcel across a room with spikes on the floor and ceiling.' },
      { file: 'gravity-courier-2', alt: 'The courier stands upside down under a ledge in the Service Shaft level.' },
    ],
  },
