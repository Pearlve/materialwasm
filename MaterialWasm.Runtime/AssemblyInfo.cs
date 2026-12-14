using System.Runtime.CompilerServices;

// The two paths sit on this layer and call its internals: the C# package, and
// the base that the .razor controls run on. The tests compile the sources
// themselves, so they need no entry here.
[assembly: InternalsVisibleTo("MaterialAOTWasm")]
[assembly: InternalsVisibleTo("MaterialAOTWasm.Base")]
[assembly: InternalsVisibleTo("MaterialAOTWasm.RealRenderer")]

// The site on the real path compiles the binding of a signal to a node itself.
[assembly: InternalsVisibleTo("materialaotrazorsite")]
