using System;
using System.Collections;
using Iara.Content;
using UnityEngine;

namespace Iara.Application
{
    public enum NavigationState { Initializing, LoadingMuseum, Museum, LoadingAR, ARExperience, ReleasingAR, Error }

    public interface INavigationContent
    {
        MuseumCatalog LoadCatalog();
        bool HasMarker(string markerId);
    }
    public sealed class MuseumVisit
    {
        public string CategoryId;
        public string[] ExpandedIds;
        public Vector2 ScrollPosition, ViewportSize;
        public float NormalizedPosition;
    }
    public interface IMuseumScene
    {
        bool IsReady { get; }
        string Error { get; }
        MuseumVisit CaptureVisit();
    }
    public interface IArScene
    {
        bool IsReady { get; }
        string Error { get; }
        IEnumerator Release();
    }
    public interface ISceneLoad
    {
        bool IsDone { get; }
        string Error { get; }
    }
    public interface ISceneGateway
    {
        string ActiveScene { get; }
        bool CanLoad(string name);
        ISceneLoad Load(string name);
    }
}
