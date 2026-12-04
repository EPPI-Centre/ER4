import { Component, Inject, OnInit, OnDestroy, ViewChild, ChangeDetectionStrategy } from '@angular/core';
import { Router } from '@angular/router';
import { ClassifierService, ClassifierModel} from '../services/classifier.service';
import { ReviewSetsService, singleNode, SetAttribute } from '../services/ReviewSets.service';
//import { BuildModelService, MVCClassifierCommand } from '../services/buildmodel.service';
import { GridDataResult } from '@progress/kendo-angular-grid';
import { SortDescriptor, orderBy } from '@progress/kendo-data-query';
import { EventEmitterService } from '../services/EventEmitter.service';
import { ConfirmationDialogService } from '../services/confirmation-dialog.service';
import { ReviewerIdentityService } from '../services/revieweridentity.service';
import { NotificationService } from '@progress/kendo-angular-notification';
import { StringKeyValue } from '../services/ItemList.service';
import { ReviewInfoService } from '../services/ReviewInfo.service';
import { KENDO_DIALOGS } from "@progress/kendo-angular-dialog";
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';


@Component({
    selector: 'BuildModelComp',
    templateUrl: './buildmodel.component.html',
    providers: [],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})

export class BuildModelComponent implements OnInit, OnDestroy {
  constructor(private router: Router,
    @Inject('BASE_URL') private _baseUrl: string,
    private _classifierService: ClassifierService,
    public _reviewSetsService: ReviewSetsService,
    //private _buildModelService: BuildModelService,
    private _eventEmitterService: EventEmitterService,
    private _confirmationDialogService: ConfirmationDialogService,
    private _ReviewerIdentityServ: ReviewerIdentityService,
    private _notificationService: NotificationService,
    private _reviewInfoService: ReviewInfoService,
    private sanitizer: DomSanitizer,
    private confirmationDialogService: ConfirmationDialogService,
    private classifierService: ClassifierService,
    private _reviewerIdentityServ: ReviewerIdentityService,
    private notificationService: NotificationService,


  ) { }

  ngOnInit() {

    this.selectedModelDropDown1 = '';
    this.selectedModelDropDown2 = '';
    if (this._reviewSetsService.ReviewSets.length == 0) this._reviewSetsService.GetReviewSets(false);
    if (this._reviewInfoService.ReviewInfo.reviewId == 0 && this._ReviewerIdentityServ.reviewerIdentity.reviewId != this._reviewInfoService.ReviewInfo.reviewId) {
      this._reviewInfoService.Fetch().then(
        () => { this._classifierService.FetchClassifierContactModelList(this._ReviewerIdentityServ.reviewerIdentity.userId); }
      )
    }
    else if (this._classifierService.ClassifierModelCurrentReviewList.length == 0) this._classifierService.FetchClassifierContactModelList(this._ReviewerIdentityServ.reviewerIdentity.userId);
  }
  public selectedModelDropDown1: string = '';
  public selectedModelDropDown2: string = '';
  public selectedModelDropDown3: string = '';
  public modelNameText: string = '';
  public DD1: number = 0;
  public DD2: number = 0;
  public DD3: number = 0;
  public usePrompts: boolean = false;

  public selectedAttribute1: SetAttribute | null = null;
  public selectedAttribute2: SetAttribute | null = null;

  public CurrentModelNameEditing: boolean = false;
  public modelN: string = '';
  public modelId: string = 'N/A';
  public popUpTitle: string = '';

  public get modelsList(): StringKeyValue[] {
    return this._classifierService.modelsList;
  }
  public selectedModel: StringKeyValue = this.modelsList[0];

  public get DataSource(): GridDataResult {
    return {
      data: orderBy(this._classifierService.ClassifierModelCurrentReviewList, this.sort),
      total: this._classifierService.ClassifierModelCurrentReviewList.length,
    };
  }
  public get selectedNode(): singleNode | null {
    return this._reviewSetsService.selectedNode;
  }
  public get nodeSelected(): singleNode | null | undefined {
    return this._eventEmitterService.nodeSelected;//SG note: not sure this is a good idea, how is this better than this.reviewSetsService.selectedNode?
  }
  CanOnlySelectRoots() {

    return true;

  }
  public get HasWriteRights(): boolean {
    return this._ReviewerIdentityServ.HasWriteRights;
  }
  public get IsSiteAdmin(): boolean {
    return this._ReviewerIdentityServ.reviewerIdentity.isSiteAdmin;
  }
  CanBuildModel() {
    //let a1: number = (this.selectedAttribute1 as SetAttribute).attribute_desc.length;
    //let a2: number = (this.selectedAttribute2 as SetAttribute).attribute_desc.length;
    if (this.selectedAttribute1 && this.selectedAttribute2 && this.modelNameText != ''
      && (this.selectedAttribute1 != this.selectedAttribute2)
    && !this.PromptsTooLong())
    {
      return true;
    }
    return false;
  }
  PromptsTooLong() {
    if (this.selectedAttribute1 && this.selectedAttribute2 &&
      this.selectedModel.key != 'oldLogReg' && this.usePrompts==true &&
          (this.getPrompt(this.selectedAttribute1.description).length >= 2000 ||
          this.getPrompt(this.selectedAttribute2.description).length >= 2000)
    )
          return true;
      else
      return false;
    }
  private canDelete: boolean = false;
  public CanDeleteModel(): boolean {

    for (var i = 0; i < this.DataSource.data.length; i++) {
      if (this.DataSource.data[i].add == true) {
        return true;
      }
    }
    return false;
  }

  public sort: SortDescriptor[] = [{
    field: 'modelId',
    dir: 'desc'
  }];
  public async openConfirmationDialogDeleteModels() {

    let counter: number = 0;
    for (var i = 0; i < this.DataSource.data.length; i++) {
      if (this.DataSource.data[i].add == true) {
        counter += 1;
      }
    }
    this._confirmationDialogService.confirm('Please confirm', 'Are you sure you want to ' +
      'delete the ' + counter + ' selected model(s) ? ', false, '')
      .then(
        (confirmed: any) => {
          console.log('User confirmed:', confirmed);
          if (confirmed) {
            this.DeleteModelSelected().then(
              (res) => {
                if (res == true) {
                  this._notificationService.show({
                    content: this.modelsToBeDeleted.length + " models have been deleted",
                    animation: { type: 'slide', duration: 400 },
                    position: { horizontal: 'center', vertical: 'top' },
                    type: { style: "info", icon: true },
                    closable: true
                  });
                }
                this.modelsToBeDeleted = [];
                this._classifierService.FetchClassifierContactModelList(this._ReviewerIdentityServ.reviewerIdentity.userId);//we refresh data in all branches, as it's not costly and we like getting a reliable list from the server side.
                this.Clear();
              },
              (error) => {
                this.modelsToBeDeleted = [];
                this._classifierService.FetchClassifierContactModelList(this._ReviewerIdentityServ.reviewerIdentity.userId)
                console.log("Error deleting models (controller side)", error);
                this.Clear();
              }
            ).catch(
              (caught) => {
                this.modelsToBeDeleted = [];
                this._classifierService.FetchClassifierContactModelList(this._ReviewerIdentityServ.reviewerIdentity.userId)
                console.log("Error deleting models (controller side, catch)", caught);
                this.Clear();
              }
            );
          }
        }
      )
      .catch(() => console.log('User dismissed the dialog (e.g., by using ESC, clicking the cross icon, or clicking outside the dialog)'));
  }
  public modelsToBeDeleted: number[] = [];
  async DeleteModelSelected(): Promise<boolean> {

    let lstStrModelIds = '';
    let res: boolean = false;
    let modelID: number = 0;
    console.log(this.DataSource);
    //alert('number in the list is: ' + this.DataSource.data.length)

    for (var i = 0; i < this.DataSource.data.length; i++) {

      if (this.DataSource.data[i].add != undefined && this.DataSource.data[i].add == true) {

        this.modelsToBeDeleted.push(this.DataSource.data[i].modelId);
      }
    }
    for (var j = 0; j < this.modelsToBeDeleted.length; j++) {
      //this.canDelete = true;
      //lstStrModelIds += this.DataSource.data[j].modelId;
      modelID = this.modelsToBeDeleted[j];
      //console.log('trying to delete this model: ' + modelID);
      res = await this._classifierService.Delete(modelID);
      if (res == null || res == undefined || res == false) {
        //an error happened. Let's stop here.
        res = false;
        break;
      }
      //else {
      //    let tmpIndex: any = this._buildModelService.ClassifierModelList.findIndex(x => x.modelId == modelID);
      //    this._buildModelService.ClassifierModelList.splice(tmpIndex, 1);
      //}
    }
    return res;
  }
  public checkBoxSelected: boolean = false;
  public checkboxClicked(dataItem: any) {

    if (dataItem.add == undefined || dataItem.add == null) {
      dataItem.add = true;
    } else {
      dataItem.add = !dataItem.add;
    }
    //console.log('trying to delete=' + dataItem.add + ' this data item(model): ' + dataItem.modelId);
    //if (dataItem.add == true) {
    //	this._buildModelService.modelToBeDeleted = dataItem.modelId;
    //}
    if (dataItem.add == true) {
      this.checkBoxSelected = true;
      //this.canDelete = true;
    } else {
      //this.canDelete = false;
    }
    //
  };
  public allModelsSelected: boolean = false;
  public selectAllModelsChange() {

    if (this.allModelsSelected == true) {
      for (var i = 0; i < this.DataSource.data.length; i++) {
        this.DataSource.data[i].add = false;
      }
      this.allModelsSelected = false;
      return;
    } else {
      for (var i = 0; i < this.DataSource.data.length; i++) {
        this.DataSource.data[i].add = true;
      }
    }
    this.allModelsSelected = true;

  }
  public sortChange(sort: SortDescriptor[]): void {
    this.sort = sort;
    console.log('sorting?' + this.sort[0].field + " ");
  }
  BackToMain() {
    this.router.navigate(['Main']);
  }


  ngOnDestroy() {
    this._reviewSetsService.selectedNode = null;
  }

  Refresh() {
    this._classifierService.FetchClassifierContactModelList(this._ReviewerIdentityServ.reviewerIdentity.userId);
  }

  SetAttrOn(node: singleNode | null | undefined) {
    //alert(JSON.stringify(node));
    if (node != null && node.nodeType == "SetAttribute") {
      this.selectedAttribute1 = node as SetAttribute;
      this.selectedModelDropDown1 = node.name;
      this.DD1 = this.selectedAttribute1.attribute_id;
    }

  }
  SetAttrNotOn(node: singleNode | null | undefined) {
    //alert(JSON.stringify(node));
    if (node != null && node != undefined && node.nodeType == "SetAttribute") {
      this.selectedAttribute2 = node as SetAttribute;
      this.selectedModelDropDown2 = node.name;
      this.DD2 = this.selectedAttribute2.attribute_id;
    }
  }
  SetAttrInference(node: singleNode | null | undefined) {
    //alert(JSON.stringify(node));
    if (node != null && node != undefined && node.nodeType == "SetAttribute") {
      let a = node as SetAttribute;
      this.selectedModelDropDown3 = node.name;
      this.DD3 = a.attribute_id;
    }
  }
  public isCollapsed: boolean = false;
  public isCollapsed2: boolean = false;
  public isCollapsed3: boolean = false;
  CloseBMDropDown1() {
    this.isCollapsed = false;
  }
  CloseBMDropDown2() {
    this.isCollapsed2 = false;
  }
  CloseBMDropDown3() {
    this.isCollapsed3 = false;
  }

  // async BuildModel(title: any) {

  //   if (this.DD1 != null && this.DD2 != null && this.modelNameText != '') {
  //     await this._classifierService.CreateAsync(title.model, this.DD1, this.DD2, -1);
  //   }
  // }

  private getPrompt(prompt: string): string {
    return prompt.match(/\/\/(.*)$/)?.[1].trim() ?? "";
  }

  BuildModel2(title: any) {
    if (this.selectedAttribute1 != null && this.selectedAttribute2 != null && this.modelNameText != '') {
      let prompts = "";
      if (this.usePrompts) {
        if (this.selectedAttribute1?.IsCodeWithLlmPrompt && this.selectedAttribute2?.IsCodeWithLlmPrompt) {
          prompts = this.getPrompt(this.selectedAttribute1.description) + "\n" + this.getPrompt(this.selectedAttribute2.description);
        }
        else {
          // tell the user that they need to add prompts
        }
      }
      this._classifierService.BuildClassifierV2(title.model, this.DD1, this.DD2, this.DD3, this.selectedModel.key, -1, prompts);
    }
  }
  public openRebuildConfirmationDialog(model: ClassifierModel) {
    this.confirmationDialogService.confirm('Please confirm', 'Are you sure you wish to rebuild this model ?', false, '')
      .then(
        (confirmed: any) => {
          //console.log('User confirmed:', confirmed);
          if (confirmed) {
            this.RebuildModel(model);
          }
          else {
            //alert('pressed cancel close dialog');
          };
        }
      )
      .catch(() => { });
  }
  async RebuildModel(model: ClassifierModel) {

    if (model.modelId > 0) {
      if (model.attributeIdOn !== undefined && model.attributeIdNotOn !== undefined) {
        await this.classifierService.CreateAsync(model.modelTitle, model.attributeIdOn, model.attributeIdNotOn, model.modelId);
      }
    }

  }
  ModelNameEdit(modelId: string, modelTitle: string) {
    // I am using the same popup as the search edit so the variable names are 'search related' //
    this.CurrentModelNameEditing = true;
    this.modelN = modelTitle;
    this.modelId = modelId;
    this.popUpTitle = "Edit model name (model ID: " + modelId + ")";
    window.scrollTo(0, 0);
  }
  CanEditModelName() {
    if (this.CanWriteName() && this.modelN.trim() != '') {
      return true;
    } else return false;
  }
  SaveModelName() {
    if (this.modelN.trim().length > 0) {
      this.classifierService.UpdateModelName(this.modelN.trim(), this.modelId);

      this.CurrentModelNameEditing = false;
      this.showNameUpdatedNotification();
    }
  }
  private showNameUpdatedNotification(): void {
    let contentSt: string = "Name / Title updated";
    this.notificationService.show({
      content: contentSt,
      animation: { type: 'slide', duration: 400 },
      position: { horizontal: 'center', vertical: 'top' },
      type: { style: "success", icon: true },
      closable: true
    });
  }
  CanWriteName(): boolean {
    if (!this._reviewerIdentityServ.HasWriteRights) {
      //one more check: is the user in the first screen?
      if (this._reviewerIdentityServ.reviewerIdentity.reviewId == 0
        && this._reviewerIdentityServ.reviewerIdentity.ticket === ""
        && this._reviewerIdentityServ.reviewerIdentity.token
        && this._reviewerIdentityServ.reviewerIdentity.token.length > 100
        && this._reviewerIdentityServ.reviewerIdentity.roles
        && this._reviewerIdentityServ.reviewerIdentity.roles.length > 0
        && this._reviewerIdentityServ.reviewerIdentity.roles.indexOf('ReadOnlyUser') == -1
        && this._reviewerIdentityServ.reviewerIdentity.daysLeftAccount >= 0
      )
        return true;
      else return false;
    }
    else return true;
  }
  CancelEditModelName() {
    this.CurrentModelNameEditing = false;
  }
  ngAfterViewInit() {

  }
  Clear() {

    this.selectedModelDropDown1 = '';
    this.selectedModelDropDown2 = '';
    this.selectedModelDropDown3 = '';
    this.modelNameText = '';
    this.DD1 = 0;
    this.DD2 = 0;
    this.DD3 = 0;
    this.selectedModel = this.modelsList[0];
  }

  public statisticsWindowOpen = false;
  public statisticsHtml: SafeHtml = '';

  openStatistics(model: ClassifierModel) {
    this.statisticsHtml =
      this.sanitizer.bypassSecurityTrustHtml(model.modelPerformance);
    this.statisticsWindowOpen = true;
}

closeStatisticsWindow() {
  this.statisticsWindowOpen = false;
}

}
