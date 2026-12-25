using System.Linq;
using Godot;

namespace Backrooms.Scripts.Components;

public partial class Vision : Node3D
{
	[Export] public float AngleOfVision = Mathf.DegToRad(60.0f);
	[Export] public float MaxVision = 40.0f;
	[Export] public float AngleBetweenRays = Mathf.DegToRad(1.5f);

	private RayCast3D[] _rays;

	public override void _Ready()
	{
		CreateRays();
	}

	//creating pre set number of rays and setting them as children

	private void CreateRays()
	{
		// Both edges of the field of vision have a ray, hence the extra one
		var rayCasts = Mathf.RoundToInt(AngleOfVision / AngleBetweenRays) + 1;
		_rays = new RayCast3D[rayCasts];

		for (var i = 0; i < rayCasts; i++)
		{
			var ray = new RayCast3D();
			var angle = (i - (rayCasts - 1) / 2f) * AngleBetweenRays;
			ray.TargetPosition = Vector3.Forward.Rotated(Vector3.Up, angle) * MaxVision;
			_rays[i] = ray;
			AddChild(ray);
		}
	}

	// Checking if ray is colliding with player
	public bool Sees(Node3D target)
	{
		return _rays.Any(ray => ray.GetCollider() == target);
	}
}
