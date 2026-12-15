using System;
using System.Collections.Generic;
using UnityEngine;

namespace BusinessEmpire.CCTV
{
    /// <summary>
    /// Shows CCTV feeds on the phone and office computer. To stay light on phones only the
    /// selected camera renders, into one 640x360 texture at about 15 frames per second,
    /// and nothing renders while nobody is watching.
    /// </summary>
    public class CCTVManager : MonoBehaviour
    {
        [SerializeField] Vector2Int resolution = new Vector2Int(640, 360);
        [SerializeField] float feedFps = 15f;

        readonly List<SecurityCamera> cameras = new List<SecurityCamera>();
        RenderTexture feed;
        SecurityCamera watched;
        float timer;
        bool renderedLastFrame;

        public IReadOnlyList<SecurityCamera> Cameras => cameras;
        public SecurityCamera Watched => watched;
        public bool IsWatching => watched != null;
        public int WatchedIndex => watched != null ? cameras.IndexOf(watched) : -1;

        /// <summary>The live picture (assign to a RawImage).</summary>
        public RenderTexture Feed
        {
            get
            {
                if (feed == null)
                {
                    feed = new RenderTexture(resolution.x, resolution.y, 16, RenderTextureFormat.Default) { name = "CCTV_Feed" };
                    feed.Create();
                }
                return feed;
            }
        }

        void Awake()
        {
            cameras.AddRange(FindObjectsByType<SecurityCamera>());
            cameras.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        void OnDestroy()
        {
            if (feed != null) { feed.Release(); Destroy(feed); }
        }

        public void Watch(int index)
        {
            if (cameras.Count == 0) return;
            index = (index % cameras.Count + cameras.Count) % cameras.Count;
            StopWatching();
            watched = cameras[index];
            if (watched.FeedCamera != null) watched.FeedCamera.targetTexture = Feed;
            timer = 0f; // first picture right away
        }

        public void Watch(SecurityCamera camera)
        {
            int index = cameras.IndexOf(camera);
            if (index >= 0) Watch(index);
        }

        public void StopWatching()
        {
            if (watched != null && watched.FeedCamera != null) watched.FeedCamera.enabled = false;
            watched = null;
            renderedLastFrame = false;
        }

        void LateUpdate()
        {
            if (watched == null || watched.FeedCamera == null) return;
            var cam = watched.FeedCamera;
            if (renderedLastFrame) { cam.enabled = false; renderedLastFrame = false; }

            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 1f / Mathf.Max(1f, feedFps);
            cam.enabled = true;          // renders once at the end of this frame
            renderedLastFrame = true;
        }
    }
}
