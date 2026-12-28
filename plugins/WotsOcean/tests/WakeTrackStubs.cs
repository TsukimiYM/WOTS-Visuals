// Minimal CPU-only Unity/game substitutes for the actual wake and gun-blast plugin source.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace UnityEngine {
 public class Object {
  public int GetInstanceID(){return GetHashCode();}
  public bool destroyed; public HideFlags hideFlags; public string name;
  public static implicit operator bool(Object o){return o!=null && !o.destroyed;}
  public static void Destroy(Object o){if(o!=null)o.destroyed=true;}
 }
 public struct Plane { public Plane(Vector3 normal,float distance){} }
 public struct Bounds { public Bounds(Vector3 a, Vector3 b){} public void Encapsulate(Vector3 v){} public void Expand(float f){} }
 public static class GeometryUtility {
  public static bool Visible=true;
  public static bool TestPlanesAABB(Plane[] p,Bounds b){return Visible;}
 }
 public struct Vector2 {
  public float x,y;
  public Vector2(float a,float b){x=a;y=b;}
  public static Vector2 zero{get{return new Vector2(0,0);}}
  public static Vector2 right{get{return new Vector2(1,0);}}
  public static Vector2 up{get{return new Vector2(0,1);}}
  public float sqrMagnitude{get{return x*x+y*y;}}
  public float magnitude{get{return (float)Math.Sqrt(sqrMagnitude);}}
  public Vector2 normalized{get{return magnitude<.000001f?new Vector2():this*(1/magnitude);}}
  public void Normalize(){float m=magnitude;if(m>1e-6f){x/=m;y/=m;}}
  public static Vector2 operator +(Vector2 a,Vector2 b){return new Vector2(a.x+b.x,a.y+b.y);}
  public static Vector2 operator -(Vector2 a,Vector2 b){return a+-b;}
  public static Vector2 operator -(Vector2 a){return a*-1;}
  public static Vector2 operator *(Vector2 a,float s){return new Vector2(a.x*s,a.y*s);}
  public static Vector2 operator *(float s,Vector2 a){return a*s;}
  public static Vector2 operator /(Vector2 a,float s){return a*(1/s);}
  public static float Dot(Vector2 a,Vector2 b){return a.x*b.x+a.y*b.y;}
  public static Vector2 Lerp(Vector2 a,Vector2 b,float t){return a+(b-a)*Mathf.Clamp01(t);}
 }
 public struct Vector3 {
  public float x,y,z;
  public Vector3(float a,float b,float c){x=a;y=b;z=c;}
  public static Vector3 zero{get{return new Vector3();}}
  public static Vector3 one{get{return new Vector3(1,1,1);}}
  public static Vector3 up{get{return new Vector3(0,1,0);}}
  public static Vector3 right{get{return new Vector3(1,0,0);}}
  public float sqrMagnitude{get{return x*x+y*y+z*z;}}
  public float magnitude{get{return (float)Math.Sqrt(sqrMagnitude);}}
  public Vector3 normalized{get{float m=magnitude;return m<1e-6f?zero:this/m;}}
  public void Normalize(){float m=magnitude;if(m>1e-6f){x/=m;y/=m;z/=m;}}
  public static Vector3 operator +(Vector3 a,Vector3 b){return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);}
  public static Vector3 operator -(Vector3 a,Vector3 b){return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);}
  public static Vector3 operator *(Vector3 v,float s){return new Vector3(v.x*s,v.y*s,v.z*s);}
  public static Vector3 operator *(float s,Vector3 v){return v*s;}
  public static Vector3 operator /(Vector3 v,float s){return new Vector3(v.x/s,v.y/s,v.z/s);}
  public static Vector3 Lerp(Vector3 a,Vector3 b,float t){return a+(b-a)*Mathf.Clamp01(t);}
 }
 public static class Mathf {
  public const float Deg2Rad=(float)(Math.PI/180.0);
  public const float Rad2Deg=(float)(180.0/Math.PI);
  public static float Tan(float x){return (float)Math.Tan(x);}
  public static float Cos(float x){return (float)Math.Cos(x);}
  public static float Sin(float x){return (float)Math.Sin(x);}
  public static float Asin(float x){return (float)Math.Asin(Clamp(x,-1f,1f));}
  public static float Exp(float x){return (float)Math.Exp(x);}
  public static int RoundToInt(float x){return (int)Math.Round(x);}
  public static int Clamp(int x,int a,int b){return Math.Max(a,Math.Min(b,x));}
  public static float Clamp(float x,float a,float b){return Math.Max(a,Math.Min(b,x));}
  public static float Clamp01(float x){return Clamp(x,0,1);}
  public static float Max(float a,float b){return Math.Max(a,b);}
  public static float Min(float a,float b){return Math.Min(a,b);}
  public static int Min(int a,int b){return Math.Min(a,b);}
  public static float Abs(float a){return Math.Abs(a);}
  public static float Sqrt(float a){return (float)Math.Sqrt(a);}
  public static float Pow(float a,float b){return (float)Math.Pow(a,b);}
  public static float Atan2(float a,float b){return (float)Math.Atan2(a,b);}
  public static float Lerp(float a,float b,float x){return a+(b-a)*Clamp01(x);}
  public static float InverseLerp(float a,float b,float x){return a==b?0:Clamp01((x-a)/(b-a));}
 }
 public class Mesh:UnityEngine.Object {
  public readonly List<Vector3> Points=new List<Vector3>();
  public readonly List<int> Indices=new List<int>();
  public readonly List<Vector2>[] UV={new List<Vector2>(),new List<Vector2>(),new List<Vector2>(),new List<Vector2>()};
  public readonly List<Vector4>[] LongUV={new List<Vector4>(),new List<Vector4>(),new List<Vector4>(),new List<Vector4>()};
  public Vector3[] vertices { get { return Points.ToArray(); } set { Points.Clear(); if(value!=null)Points.AddRange(value); } }
  public int[] triangles { get { return Indices.ToArray(); } set { Indices.Clear(); if(value!=null)Indices.AddRange(value); } }
  public Color[] colors;
  public Bounds bounds;
  public void SetUVs(int c,List<Vector4> v){LongUV[c].Clear();LongUV[c].AddRange(v);}
  public int vertexCount{get{return Points.Count;}}
  public void MarkDynamic(){}
  public void Clear(){Points.Clear();Indices.Clear();foreach(var x in UV)x.Clear();foreach(var x in LongUV)x.Clear();}
  public void SetVertices(List<Vector3> v){Points.AddRange(v);}
  public void SetUVs(int c,List<Vector2> v){UV[c].AddRange(v);}
  public void SetTriangles(List<int> i,int sub){Indices.AddRange(i);}
 }
 public class Transform : UnityEngine.Object { public Vector3 position;public Vector3 forward=new Vector3(0,0,1);public Vector3 right=new Vector3(1,0,0);public Vector3 up=new Vector3(0,1,0); }
}
public enum UnitType { Sea, Air }
public enum UnitSubType { Submarine, Merchant, Oiler, Destroyer }
public class UnitData { public float length=120,width=12;public UnitSubType unitSubtype=UnitSubType.Destroyer; }
public class Unit:UnityEngine.Object { public bool isActiveAndEnabled=true; public UnitSea unitSea; public int unitID; }
public class Trail:Ceto.AddFoamTrail { public bool isActiveAndEnabled=true; public UnityEngine.Object foamTexture=new UnityEngine.Object(); }
public class DamageableSea:UnityEngine.Object { public UnitSea parentUnitSea; public GameObject sinkingFoam; }
public class UnitSea:Unit {
 public DamageableSea damageableSea;
 public UnitData unitData=new UnitData();public Transform transform=new Transform();
 public Vector3 bowwavePosition=new Vector3(0,0,6);
 public ParticleSystem propwash,bowwave;
 public Trail[] foamTrails={new Trail(),new Trail()};
 public Ceto.AddWaveOverlayBase overlay=new Ceto.AddWaveOverlayBase();
 public void InitialiseUnit(UnitType type) {}
 public float currentSpeed=1,currentWaterLevel;
 public bool isDestroyed,isGrounded;
}
