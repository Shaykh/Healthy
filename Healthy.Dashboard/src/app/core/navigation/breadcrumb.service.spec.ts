import { TestBed } from '@angular/core/testing';

import { BreadcrumbService } from './breadcrumb.service';

describe('BreadcrumbService', () => {
  let service: BreadcrumbService;

  beforeEach(() => {
    service = TestBed.inject(BreadcrumbService);
  });

  it('Given_NewService_When_Read_Then_NoDetailLabel', () => {
    expect(service.detailLabelReadonly()).toBeNull();
  });

  it('Given_Label_When_Set_Then_TrimmedLabelExposed', () => {
    service.setDetailLabel('  Jane Doe  ');

    expect(service.detailLabelReadonly()).toBe('Jane Doe');
  });

  it('Given_BlankOrNullLabel_When_Set_Then_LabelCleared', () => {
    service.setDetailLabel('Jane Doe');

    service.setDetailLabel('   ');
    expect(service.detailLabelReadonly()).toBeNull();

    service.setDetailLabel('Jane Doe');
    service.setDetailLabel(null);
    expect(service.detailLabelReadonly()).toBeNull();
  });

  it('Given_Label_When_Cleared_Then_NoDetailLabel', () => {
    service.setDetailLabel('Jane Doe');

    service.clearDetailLabel();

    expect(service.detailLabelReadonly()).toBeNull();
  });
});
