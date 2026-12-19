using UnityEngine;

namespace JinChengZhiNong.Dispatch
{
    // Sampled from the conveyor clock, so a pause, replay or speed change cannot desync the camera.
    public sealed class DispatchCamera
    {
        readonly Camera lens;
        readonly Transform line;
        readonly Vector3 home;
        readonly Quaternion facing;
        readonly float fov;

        public DispatchCamera(Camera camera, Transform origin)
        {
            lens = camera;
            line = origin;
            home = lens.transform.position;
            facing = lens.transform.rotation;
            fov = lens.fieldOfView;
        }

        public void Restore()
        {
            if (!lens) return;
            lens.transform.SetPositionAndRotation(home, facing);
            lens.fieldOfView = fov;
        }

        public void Sample(float t)
        {
            if (!lens || !line) return;
            // Cut on pallet release, the lift and the green departure signal.
            if (t < 8)
                Shot(t / 8, new Vector3(1.65f, 2.44f, -1.65f), new Vector3(-.85f, 2.54f, -1.65f),
                    new Vector3(-.9f, 1.49f, 0), new Vector3(.87f, 1.31f, 0), 54);
            else if (t < 14.4f)
                Shot((t-8)/6.4f, new Vector3(6.7f, 3.6f, -6), new Vector3(10.5f, 3, -5),
                    new Vector3(1.3f, 1, 0), new Vector3(8, 1, 0), 43);
            else if (t < 21.55f)
                Shot((t-14.4f)/7.15f, new Vector3(12.0f, 3.8f, -1), new Vector3(11.4f, 2.3f, .35f),
                    new Vector3(8, 1.4f, 1.8f), new Vector3(8.25f, 1.8f, 4.65f), 47);
            else if (t < 25.3f)
                Shot((t-21.55f)/3.75f, new Vector3(11.2f, 3.3f, 1.5f), new Vector3(8.45f, 2.8f, 7),
                    new Vector3(7.6f, 1.5f, 6), new Vector3(8.45f, 1.5f, 15), 46);
            else if (t < 27f)
                Shot((t-25.3f)/3.7f, new Vector3(8.45f, 2.8f, 7), new Vector3(8.45f, 3.1f, 16.8f),
                    new Vector3(8.45f, 1.5f, 15), new Vector3(18.5f, 1.5f, 21.8f), 46);
            else
                Shot((t-27f)/2f, new Vector3(23.8f, 3.4f, 28), new Vector3(30.7f, 3.5f, 30),
                    new Vector3(12.5f, 1.32f, 18.35f), new Vector3(19.7f, 1.32f, 20.6f), 41);
        }

        void Shot(float k, Vector3 from, Vector3 to, Vector3 start, Vector3 end, float angle)
        {
            k = Mathf.SmoothStep(0, 1, k);
            Vector3 eye = line.TransformPoint(Vector3.Lerp(from, to, k));
            Vector3 aim = line.TransformPoint(Vector3.Lerp(start, end, k));
            lens.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, line.up));
            lens.fieldOfView = angle;
        }
    }
}
