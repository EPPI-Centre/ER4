USE [Reviewer]
GO
/****** Object:  StoredProcedure [dbo].[st_ItemsFromDoi]    Script Date: 28/11/2026 17:33:16 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE OR ALTER procedure [dbo].[st_ItemsFromDoi]
(
      @RevId INT,
	  @ItemIdsForFilter nvarchar(max),
	  @Doi nvarchar(500)
)

As

SET NOCOUNT ON

	SELECT ITEM_ID, DOI FROM TB_ITEM
		INNER JOIN fn_Split_int(@ItemIdsForFilter, ',') ids on ids.value = TB_ITEM.ITEM_ID
		where DOI = @Doi

SET NOCOUNT OFF
GO
