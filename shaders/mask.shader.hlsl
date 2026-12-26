// Turns Deferred's stencil classes into a texture compute can read: parts, terrain, buildings, grass.
//@shader Firmament/Mask
//@pass Parts   vs=Tri ps=One  ztest=8 zwrite=0 cull=0 stencil=1 read=35 comp=3
//@pass Terrain vs=Tri ps=Two  ztest=8 zwrite=0 cull=0 stencil=2 read=35 comp=3
//@pass Scenery vs=Tri ps=Three ztest=8 zwrite=0 cull=0 stencil=3 read=35 comp=3
//@pass Grass   vs=Tri ps=Four ztest=8 zwrite=0 cull=0 stencil=32 read=35 comp=3
float4 Tri(uint i : SV_VertexID) : SV_Position { return float4((i & 1) * 4.0 - 1, (i >> 1) * 4.0 - 1, 0.5, 1); }
float4 One() : SV_Target { return .25; }
float4 Two() : SV_Target { return .5; }
float4 Three() : SV_Target { return .75; }
float4 Four() : SV_Target { return 1; }
