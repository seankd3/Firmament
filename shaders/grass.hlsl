#define NEAR_BLADES 170000u /* blades past this place in the buffer are distant ones, a single triangle each */
struct Blade { float3 root; float height; float3 up; float turn; float3 tint; float width; };
