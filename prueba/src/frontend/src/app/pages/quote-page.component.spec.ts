import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApiService } from '../core/api.service';
import { QuotePageComponent } from './quote-page.component';

describe('QuotePageComponent', () => {
  const api = jasmine.createSpyObj<ApiService>('ApiService', ['createQuote', 'approveQuote', 'issueQuote']);

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [QuotePageComponent],
      providers: [provideRouter([]), { provide: ApiService, useValue: api }]
    }).compileComponents();
  });

  it('accepts today and the 60-day limit but rejects dates outside the range', () => {
    const fixture = TestBed.createComponent(QuotePageComponent);
    const component = fixture.componentInstance;
    const startDate = component.form.controls.startDate;

    expect(startDate.value).toBe(component.today);
    startDate.setValue(component.latestStartDate);
    expect(startDate.valid).toBeTrue();

    const dayAfterLimit = new Date(`${component.latestStartDate}T00:00:00.000Z`);
    dayAfterLimit.setUTCDate(dayAfterLimit.getUTCDate() + 1);
    startDate.setValue(dayAfterLimit.toISOString().slice(0, 10));

    expect(startDate.hasError('startDateRange')).toBeTrue();
  });

  it('does not send an invalid start date to the API', () => {
    const fixture = TestBed.createComponent(QuotePageComponent);
    const component = fixture.componentInstance;
    const dayBeforeToday = new Date(`${component.today}T00:00:00.000Z`);
    dayBeforeToday.setUTCDate(dayBeforeToday.getUTCDate() - 1);
    component.form.controls.startDate.setValue(dayBeforeToday.toISOString().slice(0, 10));

    component.create();

    expect(api.createQuote).not.toHaveBeenCalled();
    expect(component.form.controls.startDate.touched).toBeTrue();
  });
});