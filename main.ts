import {Component} from '@angular/core';
import {bootstrapApplication} from '@angular/platform-browser';
import {CommonModule} from '@angular/common';
import {FormsModule} from '@angular/forms';
interface Order {id:number;customer:string;amount:number;status:string;createdUtc:string}
@Component({
 selector:'app-root',standalone:true,imports:[CommonModule,FormsModule],
 template:`
 <header><div><small>OPERATIONS</small><h1>Enterprise Order Portal</h1></div><button *ngIf="token" (click)="logout()">Sign out</button></header>
 <main>
 <section *ngIf="!token" class="login"><h2>Welcome back</h2><p>Sign in to manage your order workflow.</p><form (ngSubmit)="login()"><label>Username<input name="username" [(ngModel)]="username" required></label><label>Password<input name="password" type="password" [(ngModel)]="password" required></label><button [disabled]="busy">Sign in</button></form></section>
 <ng-container *ngIf="token">
 <div class="top"><h2>Orders overview</h2><span>{{role}} access</span></div>
 <div class="stats"><article *ngFor="let s of statuses"><small>{{s}}</small><strong>{{count(s)}}</strong></article></div>
 <section><div class="top"><h2>Order queue</h2><button (click)="load()">Refresh</button></div>
 <form *ngIf="role==='Manager'" class="create" (ngSubmit)="create()"><label>Customer<input name="customer" [(ngModel)]="customer" required maxlength="120"></label><label>Amount ($)<input name="amount" type="number" [(ngModel)]="amount" min="0.01" step="0.01" required></label><button [disabled]="busy">Add order</button></form>
 <label>Filter by status<select [(ngModel)]="filter"><option>All</option><option *ngFor="let s of statuses">{{s}}</option></select></label>
 <div class="table"><table><thead><tr><th>Order</th><th>Customer</th><th>Amount</th><th>Status</th><th>Actions</th></tr></thead><tbody><tr *ngFor="let o of filtered"><td>#{{o.id}}</td><td>{{o.customer}}</td><td>{{o.amount|currency}}</td><td><span [class]="o.status.toLowerCase()">{{o.status}}</span></td><td><ng-container *ngIf="role==='Manager' && o.status==='Pending'"><button [disabled]="busy" (click)="decide(o.id,'Approved')">Approve</button> <button class="secondary" [disabled]="busy" (click)="decide(o.id,'Rejected')">Reject</button></ng-container></td></tr><tr *ngIf="!filtered.length"><td colspan="5">No orders match this filter.</td></tr></tbody></table></div></section>
 <section><div class="top"><h2>Order insights</h2><button [disabled]="busy" (click)="insights()">Generate summary</button></div><p>{{summary || 'Generate an aggregate status summary.'}}</p><small>{{source}}</small></section>
 </ng-container><p role="alert" *ngIf="error" class="error">{{error}}</p>
 </main>`,
 styles:[`:host{display:block;min-height:100vh;background:#f2f5f8;color:#172b42;font:16px system-ui}header{display:flex;justify-content:space-between;align-items:center;background:#17364d;color:white;padding:24px max(5vw,18px)}h1{font-size:26px;margin:4px 0}main{max-width:1100px;margin:auto;padding:32px 20px}section,article{background:white;border:1px solid #dbe4ea;border-radius:12px;padding:22px;margin:18px 0}.stats{display:grid;grid-template-columns:repeat(3,1fr);gap:16px}.stats article{margin:0}.stats strong{display:block;font-size:32px;margin-top:8px}.top,.create{display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap}label{display:block;margin:8px 0;font-size:14px}input,select{display:block;padding:10px;border:1px solid #b9c7d3;border-radius:6px;font:inherit;margin-top:4px}button{background:#12756c;border:none;color:white;padding:10px 14px;border-radius:6px;cursor:pointer;font:inherit}button:disabled{opacity:.5;cursor:wait}.secondary{background:#85484b}.table{overflow:auto}table{width:100%;border-collapse:collapse}td,th{text-align:left;padding:12px;border-bottom:1px solid #e4e9ed}th{font-size:13px}.pending,.approved,.rejected{padding:5px 8px;border-radius:6px;background:#f9e6a9}.approved{background:#c3ebd4}.rejected{background:#f7d0d0}.login{max-width:400px;margin:30px auto}.login input{box-sizing:border-box;width:100%}.error{color:#9a2020}@media(max-width:600px){.stats{gap:5px}.stats article{padding:12px}.create{display:block}}`]
})
class App {
 token='';role='';username='';password='';orders:Order[]=[];statuses=['Pending','Approved','Rejected'];filter='All';customer='';amount=0;summary='';source='';error='';busy=false;
 get filtered(){return this.filter==='All'?this.orders:this.orders.filter(o=>o.status===this.filter)}
 count(s:string){return this.orders.filter(o=>o.status===s).length}
 async api(path:string,method='GET',data?:unknown){const r=await fetch('http://localhost:5000/api/'+path,{method,headers:{'Content-Type':'application/json',...(this.token?{Authorization:'Bearer '+this.token}:{})},body:data===undefined?undefined:JSON.stringify(data)});if(!r.ok){if(r.status===401&&this.token)this.logout();throw new Error('Request failed ('+r.status+'). Check your credentials or retry.')}return r.json()}
 async run(action:()=>Promise<void>){this.error='';this.busy=true;try{await action()}catch(e){this.error=e instanceof Error?e.message:'Request failed'}finally{this.busy=false}}
 login(){return this.run(async()=>{const d=await this.api('login','POST',{username:this.username,password:this.password});this.token=d.token;this.role=d.role;this.password='';this.orders=await this.api('orders')})}
 logout(){this.token='';this.role='';this.orders=[];this.summary='';this.source='';this.password=''}
 load(){return this.run(async()=>{this.orders=await this.api('orders')})}
 create(){return this.run(async()=>{await this.api('orders','POST',{customer:this.customer,amount:this.amount});this.customer='';this.amount=0;this.orders=await this.api('orders')})}
 decide(id:number,status:string){return this.run(async()=>{await this.api('orders/'+id,'PATCH',{status});this.orders=await this.api('orders')})}
 insights(){return this.run(async()=>{const d=await this.api('insights');this.summary=d.summary;this.source=d.source})}
}
bootstrapApplication(App).catch(console.error);
