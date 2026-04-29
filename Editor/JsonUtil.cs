#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace ScribanGen
{
    public static class JsonUtil
    {
        public static Dictionary<string, object> ParseToPlainObject(string json)
        {
            var jObject = JObject.Parse(json);
            if (jObject.Type != JTokenType.Object)
                throw new Exception("Root JSON must be an object.");

            return (Dictionary<string, object>)ConvertElement(jObject);
        }

        private static object ConvertElement(JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Object:
                {
                    var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var p in (JObject)token)
                        dict[p.Key] = ConvertElement(p.Value);
                    return dict;
                }
                case JTokenType.Array:
                {
                    var list = new List<object>();
                    foreach (var v in (JArray)token)
                        list.Add(ConvertElement(v));
                    return list;
                }
                case JTokenType.String: return token.Value<string>() ?? "";
                case JTokenType.Integer: return token.Value<long>();
                case JTokenType.Float: return token.Value<double>();
                case JTokenType.Boolean: return token.Value<bool>();
                case JTokenType.Null: return null!;
                default: return token.ToString();
            }
        }
    }
}
#endif
