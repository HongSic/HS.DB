using System;
using System.Data.Common;
using System.Text;
using HS.Database.Result;
using HS.Utils.Text;
using System.Collections.Generic;

namespace HS.Utils
{
    public static class DBUtils
    {
        #region Type
        public static readonly Type TYPE_STRING = typeof(string);

        #region Numric
        public static readonly Type TYPE_BYTE = typeof(byte);
        public static readonly Type TYPE_SBYTE = typeof(sbyte);
        public static readonly Type TYPE_SHORT = typeof(short);
        public static readonly Type TYPE_USHORT = typeof(ushort);
        public static readonly Type TYPE_INT = typeof(int);
        public static readonly Type TYPE_UINT = typeof(uint);
        public static readonly Type TYPE_LONG = typeof(long);
        public static readonly Type TYPE_ULONG = typeof(ulong);
        public static readonly Type TYPE_FLOAT = typeof(float);
        public static readonly Type TYPE_DOUBLE = typeof(double);
        public static readonly Type TYPE_DECIMAL = typeof(decimal);
        #endregion
        #region Time / Date
        public static readonly Type TYPE_TIMESPAN = typeof(TimeSpan);
        public static readonly Type TYPE_DATETIME = typeof(DateTime);
        public static readonly Type TYPE_DATETIME_OFFSET = typeof(DateTimeOffset);
        #endregion
        #region Array
        public static readonly Type TYPE_ARRAY_BYTE = typeof(byte[]);
        public static readonly Type TYPE_LIST_BYTE = typeof(List<byte>);
        #endregion

        public static bool IsTypeInteger(this Type type)
        {
            return
                type == TYPE_BYTE || type == TYPE_SBYTE ||
                type == TYPE_SHORT || type == TYPE_USHORT ||
                type == TYPE_INT || type == TYPE_UINT ||
                type == TYPE_LONG || type == TYPE_ULONG;
        }
        public static bool IsTypeNumeric(this Type type)
        {
            return type == TYPE_FLOAT || type == TYPE_DOUBLE || type == TYPE_DECIMAL;
        }
        public static bool IsTypeDateTime(this Type type)
        {
            return type == TYPE_DATETIME || type == TYPE_DATETIME_OFFSET;
        }
        #endregion

        #region JSONException
        public static string JSONException(this DbException ex) { return JSONException(ex, "데이터베이스 문제로 명령이 실패하였습니다."); }
        public static string JSONException(this DbException ex, string Message)
        {
            StringBuilder sb = new StringBuilder("{\"result\":\"fail\",\"message\":\"");
            sb.Append(JSONUtils.EncodeJSON(Message)).Append("\",");
            sb.Append("\"exception\": {\"code\":").Append(ex.ErrorCode).Append(",\"message\": \"").Append(ex.Message.EncodeJSON());
            sb.Append("\"}}");
            return sb.ToString();
        }
        /// <summary>오류 번호를 따로 주는 드라이버용 (MSSQL 의 SqlException.Number 등).</summary>
        public static string JSONException(this DbException ex, string Message, int Code)
        {
            StringBuilder sb = new StringBuilder("{\"result\":\"fail\",\"message\":\"");
            sb.Append(JSONUtils.EncodeJSON(Message)).Append("\",");
            sb.Append("\"exception\": {\"code\":").Append(Code).Append(",\"message\": \"").Append(ex.Message.EncodeJSON());
            sb.Append("\"}}");
            return sb.ToString();
        }
        #endregion

        #region ToJSON
        public static string ToJSON(this DBResult data, bool Bracket = true, bool KeyValuePair = false)
        {
            if (data == null) return null;

            int cnt = data.Columns.Length;
            if (cnt > 0)
            {
                StringBuilder sb = new StringBuilder(Bracket ? "{" : ""); //"{\"status\":\"ok\",\"message\":\"목록을 불러왔습니다.\","
                
                StringBuilder sb_type = new StringBuilder("\"types\":[");

                if (KeyValuePair)
                {
                    sb_type.AppendFormat("\"{0}\"", GetTypeString(data.Columns[0].Type));
                    for (int i = 1; i < cnt; i++) sb_type.AppendFormat(",\"{0}\"", GetTypeString(data.Columns[i].Type));

                    sb_type.Append("]");
                    sb.Append(sb_type.ToString()).Append(",\"rows\":[");
                }
                else
                {
                    StringBuilder sb_name = new StringBuilder("\"cols\":[");

                    sb_name.AppendFormat("\"{0}\"", data.Columns[0].Name);
                    sb_type.AppendFormat("\"{0}\"", GetTypeString(data.Columns[0].Type));
                    for (int i = 1; i < cnt; i++)
                    {
                        sb_type.AppendFormat(",\"{0}\"", GetTypeString(data.Columns[i].Type));
                        sb_name.AppendFormat(",\"{0}\"", data.Columns[i].Name);
                    }

                    sb_name.Append("]");
                    sb_type.Append("],");
                    sb.Append(sb_type.ToString()).Append(sb_name.ToString()).Append(",\"rows\":[");
                }

                if (cnt > 0)
                {
                    bool first = true;
                    while (data.MoveNext())
                    {
                        for (int i = 0; i < data.ColumnsCount; i++)
                        {
                            if (KeyValuePair)
                            {
                                if (i == 0) sb.Append(first ? "{" : ",{").AppendFormat("\"{0}\": {1}", data.Columns[i], JSONUtils.ToStringForJSON(data[0]));
                                else sb.AppendFormat(",\"{0}\":{1}", data.Columns[i], JSONUtils.ToStringForJSON(data[i]));
                            }
                            else
                            {
                                if (i == 0) sb.AppendFormat((first ? "[{0}" : ",[{0}"), JSONUtils.ToStringForJSON(data[0]));
                                else sb.AppendFormat(",{0}", JSONUtils.ToStringForJSON(data[i]));
                            }
                        }
                        sb.Append(KeyValuePair ? "}" : "]");
                        first = false;
                    }
                }
                sb.Append("]");
                if (Bracket) sb.Append("}");
                return sb.ToString();
            }
            else return Bracket ? "{}" : "";
        }

        public static string ToJSON(this DbDataReader reader, bool Bracket = true, bool KeyValuePair = false)
        {
            if (reader == null) return null;

            int cnt = reader.FieldCount;
            if (cnt > 0)
            {
                StringBuilder sb = new StringBuilder(Bracket ? "{" : ""); //"{\"status\":\"ok\",\"message\":\"목록을 불러왔습니다.\","

                StringBuilder sb_type = new StringBuilder("\"types\":[");

                string[] column = new string[cnt];
                column[0] = reader.GetName(0);
                if (KeyValuePair)
                {
                    sb_type.AppendFormat("\"{0}\"", GetTypeString(reader.GetFieldType(0)));
                    for (int i = 1; i < cnt; i++)
                    {
                        column[i] = reader.GetName(i);
                        sb_type.AppendFormat(",\"{0}\"", GetTypeString(reader.GetFieldType(i)));
                    }

                    sb_type.Append("]");
                    sb.Append(sb_type.ToString()).Append(",\"rows\":[");
                }
                else
                {
                    StringBuilder sb_name = new StringBuilder("\"cols\":[");

                    sb_name.AppendFormat("\"{0}\"", column[0]);
                    sb_type.AppendFormat("\"{0}\"", GetTypeString(reader.GetFieldType(0)));
                    for (int i = 1; i < cnt; i++)
                    {
                        column[i] = reader.GetName(i);
                        sb_type.AppendFormat(",\"{0}\"", GetTypeString(reader.GetFieldType(i)));
                        sb_name.AppendFormat(",\"{0}\"", column[i]);
                    }

                    sb_name.Append("]");
                    sb_type.Append("],");
                    sb.Append(sb_type.ToString()).Append(sb_name.ToString()).Append(",\"rows\":[");
                }

                if (cnt > 0)
                {
                    bool first = true;
                    while (reader.Read())
                    {
                        for (int i = 0; i < column.Length; i++)
                        {
                            if (KeyValuePair)
                            {
                                if (i == 0) sb.Append(first ? "{" : ",{").AppendFormat("\"{0}\": {1}", column[i], JSONUtils.ToStringForJSON(reader[i]));
                                else sb.AppendFormat(",\"{0}\":{1}", column[i], JSONUtils.ToStringForJSON(reader[i]));
                            }
                            else
                            {
                                if (i == 0) sb.AppendFormat((first ? "[{0}" : ",[{0}"), JSONUtils.ToStringForJSON(reader[i]));
                                else sb.AppendFormat(",{0}", JSONUtils.ToStringForJSON(reader[i]));
                            }
                        }
                        sb.Append(KeyValuePair ? "}" :"]");
                        first = false;
                    }
                }
                sb.Append("]");
                if (Bracket) sb.Append("}");
                return sb.ToString();
            }
            else return Bracket ? "{}" : "";
        }
        #endregion

        public static string GetString(object value, bool Quote = true)
        {
            if (value == null) return null;
            else
            {
                Type type = value.GetType();
                if (type == typeof(DBNull)) return null;
                else if (type == TYPE_ARRAY_BYTE) return System.Convert.ToBase64String((byte[])value, Base64FormattingOptions.None);
                else if (IsTypeInteger(type) || IsTypeNumeric(type)) return Quote ? string.Format("\"{0}\"", value.ToString()) : value.ToString();
                else return Quote ? string.Format("\"{0}\"", value.ToString()) : value.ToString();
            }
        }
        public static string GetTypeString(Type type)
        {
            if (IsTypeInteger(type)) return "integer";
            if (IsTypeNumeric(type)) return "numeric";
            if (type == TYPE_ARRAY_BYTE) return "array_byte";
            if (IsTypeDateTime(type)) return "datetime";
            if (type == TYPE_TIMESPAN) return "timespan";
            else return "string";
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        public static string GetDBString(object value) { return GetDBString(value, false); }
        /// <summary>
        /// 값을 SQL 글자로 만든다 (매개변수를 쓰지 않는 Unsafe 계열용 — 될 수 있으면 매개변수를 쓸 것).
        /// 글자 값의 작은따옴표는 두 번 써서 막는다. 수는 문화권과 무관하게, 날짜는 24시간제로.
        /// </summary>
        /// <param name="value"></param>
        /// <param name="EscapeBackslash">역슬래시도 두 번 쓴다 (MySQL / MariaDB 는 역슬래시가 탈출 문자)</param>
        public static string GetDBString(object value, bool EscapeBackslash)
        {
            if (value == null || value is DBNull) return "null";
            var type = value.GetType();
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            if (value is bool) return (bool)value ? "1" : "0";
            if (IsTypeInteger(type) || IsTypeNumeric(type)) return System.Convert.ToString(value, inv);
            if (type == TYPE_ARRAY_BYTE || type == TYPE_LIST_BYTE) return "0x" + ToHex((IEnumerable<byte>)value);

            string _value;
            if (value is DateTime) _value = ((DateTime)value).ToString("yyyy-MM-dd HH:mm:ss.fff", inv);
            else if (value is DateTimeOffset) _value = ((DateTimeOffset)value).ToString("yyyy-MM-dd HH:mm:ss.fff", inv);
            else if (value is TimeSpan) _value = ToTimeString((TimeSpan)value);
            else _value = System.Convert.ToString(value, inv);

            _value = _value.Replace("'", "''");
            if (EscapeBackslash) _value = _value.Replace("\\", "\\\\");
            return "'" + _value + "'";
        }
        /// <summary>바이트를 16진 글자로 (접두어 없이).</summary>
        public static string ToHex(IEnumerable<byte> Data)
        {
            StringBuilder sb = new StringBuilder();
            foreach (byte b in Data) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }
        /// <summary>시간 간격을 [-]hh:mm:ss.fff 로 (24시간이 넘으면 시간이 커진다).</summary>
        public static string ToTimeString(TimeSpan Time)
        {
            var t = Time.Duration();
            return string.Format("{0}{1:00}:{2:00}:{3:00}.{4:000}", Time < TimeSpan.Zero ? "-" : "", (int)t.TotalHours, t.Minutes, t.Seconds, t.Milliseconds);
        }
    }
}
