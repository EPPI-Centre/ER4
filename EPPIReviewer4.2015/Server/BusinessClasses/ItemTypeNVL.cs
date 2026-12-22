using Csla;
using Csla.Core;
using Csla.Security;
using Csla.Serialization;
using Csla.Server;
using Csla.Silverlight;
using ERxWebClient2.Controllers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
//using Csla.Validation;

namespace BusinessLibrary.BusinessClasses
{
    [Serializable]
    [MobileFactory("BusinessLibrary.BusinessClasses.ItemTypeNVLFactory, BusinessLibrary", "FetchItemTypeNVL")]
    public class ItemTypeNVL : NameValueListBase<int, string>
    {
#if SILVERLIGHT
    public ItemTypeNVL() { }

    public static void GetItemTypeNVL(EventHandler<DataPortalResult<ItemTypeNVL>> handler)
    {
      DataPortal<ItemTypeNVL> dp = new DataPortal<ItemTypeNVL>();
      dp.FetchCompleted += handler;
      dp.BeginFetch();
    }
#endif

        internal void SetReadOnlyFlag(bool flag)
        {
            IsReadOnly = flag;
        }

        public string GetItemTypeName(int ItemTypeId)
        {
            string returnValue = string.Empty;
            foreach (var oneItem in this)
            {
                if (oneItem.Key == ItemTypeId)
                {
                    returnValue = oneItem.Value;
                    break;
                }
            }
            return returnValue;
        }
        public int GetItemTypeId(string ItemTypeName)
        {
            //Generic
            ItemTypeName = ItemTypeName.ToLower();
            foreach (var oneItem in this)
            {
                if (oneItem.Value.ToLower() == ItemTypeName)
                {
                    return oneItem.Key;
                }
            }
            //didn't find it, we'll try "Generic"
            foreach (var oneItem in this)
            {
                if (oneItem.Value.ToLower() == "Generic")
                {
                    return oneItem.Key;
                }
            }
            //still didn't find it, we'll try the last element we have
            if (this.Count > 0)
            {
                return this[this.Count - 1].Key;
            }
            //we did not have anything(!!) we'll return -1!
            return -1;
        }
    }
}
