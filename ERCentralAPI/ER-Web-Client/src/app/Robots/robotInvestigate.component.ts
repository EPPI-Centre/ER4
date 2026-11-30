import { Component, Inject, OnInit, OnDestroy, ViewChild, Input, Output, EventEmitter, ChangeDetectionStrategy } from '@angular/core';
import { Router } from '@angular/router';
import { ReviewService } from '../services/review.service';
import { ReviewerIdentityService } from '../services/revieweridentity.service';
import { ReviewInfoService } from '../services/ReviewInfo.service';
import { ModalService } from '../services/modal.service';
import { EventEmitterService } from '../services/EventEmitter.service';
import { ReviewSetsService, ReviewSet, singleNode, SetAttribute } from '../services/ReviewSets.service'
import { codesetSelectorComponent } from '../CodesetTrees/codesetSelector.component';
import { NotificationService } from '@progress/kendo-angular-notification';
import { faArrowsRotate, faSpinner } from '@fortawesome/free-solid-svg-icons';
import { iInvestigate, iRobotInvestigate, iRobotSettings, RobotsService } from '../services/Robots.service';
import { encodeBase64, saveAs } from '@progress/kendo-file-saver';
import { Helpers } from '../helpers/HelperMethods';
import { ConfirmationDialogService } from '../services/confirmation-dialog.service';
import { DOCUMENT } from '@angular/common';

@Component({
    selector: 'RobotInvestigate',
    templateUrl: './robotInvestigate.component.html',
    providers: [],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})


export class RobotInvestigate implements OnInit, OnDestroy {
  constructor(private router: Router,
    @Inject('BASE_URL') private _baseUrl: string,
    @Inject(DOCUMENT) private document: Document,
    private _reviewerIdentityServ: ReviewerIdentityService,
    private _reviewInfoService: ReviewInfoService,
    private _robotsService: RobotsService,
    private _reviewSetsService: ReviewSetsService,
    private _eventEmitterService: EventEmitterService,
    private _notificationService: NotificationService,
    private notificationService: NotificationService,
    private _confirmationDialogService: ConfirmationDialogService,
  ) { }

  @Input() Context: string = "";
  ngOnInit() {
    this._reviewSetsService.selectedNode = null;
    //this block allows to reload the page from scratch AND ensure the current user has all the rights they need
    //it's especially useful in dev
    if (this._reviewInfoService.ReviewInfo.reviewId == 0) {
      this._reviewInfoService.Fetch().then(() => {
        this.CheckUserRights();
        void this._robotsService.GetInvestigateList();
        });
    }
    else this.CheckUserRights();
    void this._robotsService.GetInvestigateList();
    if (this._reviewSetsService.ReviewSets.length == 0) this._reviewSetsService.GetReviewSets(true);
    if (this._robotsService.RobotsList.length == 0) this._robotsService.GetRobotsList();
  }
  private CheckUserRights() {
    if (!this._reviewerIdentityServ.UserCanGPTinvestigate || !this._reviewInfoService.ReviewInfo.hasCreditForRobots) {
      this.router.navigate(['home']);
    }
  }
  public isCollapsedRobotInvestigate: boolean = false;
  public isCollapsedRobotInvestigate2: boolean = false;
  public selectedRobotInvestigateTextOption: string = "title";
  public DD1: number = 0;
  public DD2: number = 0;
  public DD1Name: string = "";
  public DD2Name: string = "";
  public selectedAttributeDropDown1: string = '';
  public selectedAttributeDropDown2: string = '';
  public queryInputForRobot: string = '';
  faArrowsRotate = faArrowsRotate;
  faSpinner = faSpinner;
  public busyInvestigating: boolean = false;
  public sampleSize: number = 20;
  public InvestigateDialogVisible = false;
  public CurrentModelNameEditing: boolean = false;
  public reportN: string = '';
  public investigateId: string = 'N/A';
  public popUpTitle: string = '';
  private itemTooltip?: HTMLElement;

  public get HasWriteRights(): boolean {
    return this._reviewerIdentityServ.HasWriteRights
  }
  public SelectInvestigation(investigateId: number): void {
  this.SelectedInvestigateId = investigateId;
  this.InvestigateDialogVisible = true;
}
public TextFromInvestigateTextOption(option: string): string {
  return this._robotsService.TextFromInvestigateTextOption(option);
}
public CloseInvestigateDialog(): void {
  this.InvestigateDialogVisible = false;
  this.SelectedInvestigateId = null;
}

  CloseBMDropDown1() {

    this.isCollapsedRobotInvestigate = false;
  }
  CloseBMDropDown2() {

    this.isCollapsedRobotInvestigate2 = false;
  }

  CanOnlySelectRoots() {
    return true;
  }
  public get Investigations(): iInvestigate[] {
  return this._robotsService.InvestigateList;
}
public SelectedInvestigateId: number | null = null;

public get SelectedInvestigation(): iInvestigate | null {
  return this.Investigations.find(
    item => item.investigateId === this.SelectedInvestigateId
  ) ?? null;
}
ReportNameEdit(investigateId: string, reportName: string) {
    this.CurrentModelNameEditing = true;
    this.reportN = reportName;
    this.investigateId = investigateId;
    this.popUpTitle = "Edit investigation report name"; // (report ID: " + investigateId + ")";
    window.scrollTo(0, 0);
  }
  CanEditReportName() {
    if (this.CanWriteName() && this.reportN.trim() != '') {
      return true;
    } else return false;
  }
  async SaveReportName(): Promise<void> {
  const name = this.reportN.trim();
  if (!name) return;

  const updated = await this._robotsService.UpdateInvestigateName(
    Number(this.investigateId),
    name
  );

  if (!updated) return;

  await this._robotsService.GetInvestigateList();
  this.CurrentModelNameEditing = false;
  this.showNameUpdatedNotification();
}

  private showNameUpdatedNotification(): void {
    let contentSt: string = "Report title updated";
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
  CancelEditReportName() {
    this.CurrentModelNameEditing = false;
  }
  public ConfirmDeleteInvestigation(investigation: iInvestigate): void {
  this._confirmationDialogService
    .confirm(
      'Please confirm',
      `Are you sure you want to delete the report entitled: "${investigation.reportName}"?`,
      false,
      ''
    )
    .then((confirmed: boolean) => {
  if (confirmed) {
    return this._robotsService.DeleteInvestigate(investigation.investigateId);
  }
  return false;
})
}

  public get RobotSettings(): iRobotSettings {
    return this._robotsService.RobotSetting;
  }
  public get RobotsList() {
    return this._robotsService.RobotsList;
  }

  RobotChanged(event: Event) {
    let name = (event.target as HTMLOptionElement).value;
    this._robotsService.RobotSetting.robotName = name;
  }

  public SaveInvestigation(investigation: iInvestigate): void {
  const content = investigation.reportSave;
  if (!content) return;

  const fallbackName = `Investigate-${investigation.investigateId}`;
  const fileName = (investigation.reportName || fallbackName)
    .trim()
    .replace(/[<>:"/\\|?*\x00-\x1F]/g, '_')
    .replace(/[. ]+$/g, '') || fallbackName;

  saveAs(
    new Blob([content], { type: 'text/html;charset=utf-8' }),
    `${fileName}.html`
  );
}

  public get nodeSelected(): singleNode | null | undefined {
    return this._eventEmitterService.nodeSelected;//SG note: not sure this is a good idea, how is this better than this.reviewSetsService.selectedNode?
  }
  SetAttr1(node: singleNode | null | undefined) {
    if (node != null && node.nodeType == "SetAttribute") {
      let a = node as SetAttribute;
      this.selectedAttributeDropDown1 = node.name;
      this.DD1 = a.attribute_id;
      this.DD1Name = a.attribute_name;
    }
  }
  SetAttr2(node: singleNode | null | undefined) {
    if (node != null && node.nodeType == "SetAttribute") {
      let a = node as SetAttribute;
      this.selectedAttributeDropDown2 = node.name;
      this.DD2 = a.attribute_id;
      this.DD2Name = a.attribute_name;
    }
  }
  public get WhatToSubmitPartialText(): string {
    if (this.selectedRobotInvestigateTextOption == "info") return "info box";
    else return "highlighted text";
  }
 
  ngOnDestroy() {

  }
  ngAfterViewInit() {

  }

  public get CannotRunRobotInvestigate(): boolean { // this feels a bit backwards, as it returns TRUE to disable the control
    if (!this.HasWriteRights) return true;
    else if (!this._reviewInfoService.ReviewInfo.canUseRobots) return true;
    else if (this._robotsService.RobotSetting.robotName == "") return true;
    else if (this.selectedAttributeDropDown1 && this.queryInputForRobot.trim().length > 15 && this.busyInvestigating == false) {
      if (this.selectedRobotInvestigateTextOption == 'title') return false;
      else if (this.selectedRobotInvestigateTextOption != 'title' && this.selectedAttributeDropDown2) return false;
    }
    return true;
  }

  public async RunRobotInvestigateCommand() {
    if (this.selectedRobotInvestigateTextOption == 'title') {
      this.sampleSize = Math.min(this.sampleSize, 150)
    };
    let cmd: iRobotInvestigate = {
      robotName: this._robotsService.RobotSetting.robotName,
      queryForRobot: this.queryInputForRobot,
      getTextFrom: this.selectedRobotInvestigateTextOption,
      itemsWithThisAttribute: this.DD1,
      itemsWithThisAttributeName: this.DD1Name,
      textFromThisAttribute: this.DD2,
      textFromThisAttributeName: this.DD2Name,
      sampleSize: this.sampleSize,
      returnMessage: "",
      returnResultText: "",
      returnItemIdList: ""
    };
    this._notificationService.show({
      content: "Query submitted to server",
      position: { horizontal: 'center', vertical: 'top' },
      animation: { type: 'fade', duration: 500 },
      type: { style: 'success', icon: true },
      hideAfter: 4500
    });
    this.busyInvestigating = true;
    let res = await this._robotsService.RunRobotInvestigateCommand(cmd);
    if (res.returnMessage != "Error") {
      await this._robotsService.GetInvestigateList();
      //no need to handle errors here - we do that in the service as usual
      //this.confirmationDialogService..ShowInformationalModal(res.returnMessage, "GPT4 result");
      this._notificationService.show({
        content: "LLM result: " + res.returnMessage,
        position: { horizontal: 'center', vertical: 'top' },
        animation: { type: 'fade', duration: 500 },
        type: { style: 'success', icon: true },
        hideAfter: 4500
      });
    }
    this.busyInvestigating = false;
  }
  BackToMain() {
    this.router.navigate(['Main']);
  }

  public ShowItemTooltip(event: MouseEvent): void {
  if (!(event.target instanceof Element)) return;

  const citation = event.target.closest<HTMLElement>('.investigate-item-reference');
  const text = citation?.getAttribute('aria-label');
  if (!citation || !text) return;

  if (!this.itemTooltip) {
    this.itemTooltip = this.document.createElement('div');
    this.itemTooltip.className = 'investigate-item-tooltip';
    this.document.body.appendChild(this.itemTooltip);
  }

  this.itemTooltip.textContent = text;
  this.itemTooltip.style.display = 'block';

  const anchor = citation.getBoundingClientRect();
  const tooltip = this.itemTooltip.getBoundingClientRect();
  const padding = 12;
  const gap = 8;

  const maxLeft = Math.max(padding, window.innerWidth - tooltip.width - padding);
  const left = Math.min(maxLeft, Math.max(
    padding,
    anchor.left + (anchor.width - tooltip.width) / 2
  ));

  let top = anchor.top - tooltip.height - gap;
  if (top < padding) top = anchor.bottom + gap;
  top = Math.min(
    Math.max(padding, window.innerHeight - tooltip.height - padding),
    top
  );

  this.itemTooltip.style.left = `${left}px`;
  this.itemTooltip.style.top = `${top}px`;
}

public HideItemTooltip(event: MouseEvent): void {
  if (!(event.target instanceof Element)) return;

  const citation = event.target.closest('.investigate-item-reference');
  if (!citation) return;

  if (event.relatedTarget instanceof Node && citation.contains(event.relatedTarget)) return;
  if (this.itemTooltip) this.itemTooltip.style.display = 'none';
}

}


